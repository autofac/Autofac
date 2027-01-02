// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using System.Reflection;
using System.Text;
using Autofac.Core.Resolving;
using Autofac.Core.Resolving.Middleware;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Diagnostics;
using Autofac.Util;

namespace Autofac.Core.Activators.Reflection;

/// <summary>
/// Uses reflection to activate instances of a type.
/// </summary>
public class ReflectionActivator : InstanceActivator, IInstanceActivator
{
    [DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)]
    private readonly Type _implementationType;
    private readonly Parameter[] _configuredProperties;
    private readonly Parameter[] _defaultParameters;
    private readonly bool _requiresServiceKeyParameter;

    private ConstructorBinder[]? _constructorBinders;
    private ConstructorBinder? _singleConstructor;
    private bool _anyRequiredMembers;
    private InjectablePropertyState[]? _defaultFoundPropertySet;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReflectionActivator"/> class.
    /// </summary>
    /// <param name="implementationType">Type to activate.</param>
    /// <param name="constructorFinder">Constructor finder.</param>
    /// <param name="constructorSelector">Constructor selector.</param>
    /// <param name="configuredParameters">Parameters configured explicitly for this instance.</param>
    /// <param name="configuredProperties">Properties configured explicitly for this instance.</param>
    public ReflectionActivator(
        [DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type implementationType,
        IConstructorFinder constructorFinder,
        IConstructorSelector constructorSelector,
        IEnumerable<Parameter> configuredParameters,
        IEnumerable<Parameter> configuredProperties)
        : base(implementationType)
    {
        if (configuredParameters == null)
        {
            throw new ArgumentNullException(nameof(configuredParameters));
        }

        if (configuredProperties == null)
        {
            throw new ArgumentNullException(nameof(configuredProperties));
        }

        _implementationType = implementationType;
        _requiresServiceKeyParameter = UsesServiceKeyAttributeCached(implementationType);
        ConstructorFinder = constructorFinder ?? throw new ArgumentNullException(nameof(constructorFinder));
        ConstructorSelector = constructorSelector ?? throw new ArgumentNullException(nameof(constructorSelector));
        _configuredProperties = configuredProperties.ToArray();
        _defaultParameters = configuredParameters.Concat(new Parameter[] { new AutowiringParameter(), new DefaultValueParameter() }).ToArray();
    }

    /// <summary>
    /// Gets the constructor finder.
    /// </summary>
    public IConstructorFinder ConstructorFinder
    {
        get;
    }

    /// <summary>
    /// Gets the constructor selector.
    /// </summary>
    public IConstructorSelector ConstructorSelector
    {
        get;
    }

    /// <summary>
    /// Gets a value indicating whether the activation pipeline needs a keyed service parameter for this type.
    /// </summary>
    internal bool RequiresServiceKeyParameter => _requiresServiceKeyParameter;

    /// <inheritdoc/>
    public void ConfigurePipeline(IComponentRegistryServices componentRegistryServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (componentRegistryServices is null)
        {
            throw new ArgumentNullException(nameof(componentRegistryServices));
        }

        if (pipelineBuilder is null)
        {
            throw new ArgumentNullException(nameof(pipelineBuilder));
        }

        // Precompute required-member and settable-property metadata once at build time.
        _anyRequiredMembers = HasAnyRequiredMembers();
        InitializeInjectablePropertySet();

        // Read from this registration's pipeline, so it's captured per pipeline rather than stored on an activator
        // that several registrations may share.
        var deferRequiredProperties = _anyRequiredMembers && AllowsCircularPropertyDependencies(pipelineBuilder);

        // Build constructor binders once; runtime activation reuses them.
        var binders = CreateConstructorBinders();

        if (TryConfigureSingleConstructorActivation(pipelineBuilder, binders, deferRequiredProperties))
        {
            return;
        }

        _constructorBinders = binders;

        pipelineBuilder.Use(ToString(), PipelinePhase.Activation, MiddlewareInsertionMode.EndOfPhase, (context, next) =>
        {
            context.Instance = ActivateInstance(context, context.Parameters, deferRequiredProperties);

            next(context);
        });
    }

    /// <summary>
    /// Compiles the constructor ahead of the first activation, if every activation uses the same one.
    /// </summary>
    internal void CompileConstructor() => _singleConstructor?.CompileInvoker();

    /// <summary>
    /// Determines if any constructor parameters or settable properties on the
    /// type have a <see cref="ServiceKeyAttribute"/>, which would require
    /// special handling in the activation pipeline.
    /// </summary>
    /// <param name="implementationType">The type to inspect.</param>
    /// <returns><see langword="true"/> if the type uses the <see cref="ServiceKeyAttribute"/>; otherwise, <see langword="false"/>.</returns>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2072:UnrecognizedReflectionPattern",
        Justification = "Recurses into BaseType to inspect declared members level-by-level. BaseType members are preserved via the derived type's ActivatorMemberTypes annotation; if a base member is trimmed it simply is not found, matching the documented best-effort behavior.")]
    private static bool UsesServiceKeyAttribute([DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type implementationType)
    {
        // Intentionally not picky about _which_ constructor or property has the
        // attribute. If a different constructor is picked via constructor
        // binder/selector, it's fine; we just want to try to shortcut the case
        // where we "may or may not need it." If you mark a property with the
        // attribute but never inject properties, we'll still provide the
        // parameter "just in case" you change your mind at runtime.
        //
        // Each level is skipped when its assembly's metadata rules the attribute out, which
        // is true of most assemblies. Base types are still visited, because a base type in
        // another assembly may declare the attribute.
        if (ServiceKeyAttributeCache.TypeMayDeclareServiceKey(implementationType) &&
            DeclaredMembersUseServiceKeyAttribute(implementationType))
        {
            return true;
        }

        var baseType = implementationType.BaseType;
        if (baseType is not null && baseType != typeof(object))
        {
            // IL2072 suppressed on this method: baseType is unannotated but its members
            // are preserved transitively via the derived type's annotation.
            return UsesServiceKeyAttributeCached(baseType);
        }

        return false;
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2070:UnrecognizedReflectionPattern",
        Justification = "This is a best-effort scan for [ServiceKey] across all constructors and properties, including non-public ones. Autofac's trim/AOT contract preserves only public constructors and properties (see ActivatorMemberTypes); if a non-public member is trimmed away, it simply is not found here, which matches the documented behavior that non-public activation is not trim/AOT-safe. No public member that drives activation is missed.")]
    private static bool DeclaredMembersUseServiceKeyAttribute([DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type implementationType)
    {
        // We scan DeclaredOnly members here, and UsesServiceKeyAttribute recurses into the
        // base type (memoized per type via ServiceKeyUsageByType). This is critical for
        // performance: scanning *inherited* members via GetProperties on a derived type
        // yields PropertyInfo objects whose ReflectedType is the derived type, so the
        // per-member attribute cache misses on every (derived type x inherited member)
        // pair - O(types x inherited members) of attribute reflection. Scanning
        // DeclaredOnly anchors each member to its declaring type so the cache is shared
        // across all derived types.
        //
        // This also makes the scan more conservative than the one it replaces: it now
        // additionally sees private base properties, members hidden by new or override,
        // and base constructor parameters. That is safe - the flag only gates whether
        // the key parameter is offered, and KeyedServiceKeyParameter.CanSupplyValue
        // re-checks the attribute per parameter - so a false positive costs one unused
        // Parameter, never a wrong injection.
        const BindingFlags DeclaredMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        foreach (var constructor in implementationType.GetConstructors(DeclaredMembers))
        {
            foreach (var parameter in constructor.GetParameters())
            {
                if (ServiceKeyAttributeCache.ParameterHasServiceKey(parameter))
                {
                    return true;
                }
            }
        }

        foreach (var property in implementationType.GetProperties(DeclaredMembers))
        {
            if (property.CanWrite && ServiceKeyAttributeCache.PropertyHasServiceKey(property))
            {
                return true;
            }
        }

        return false;
    }

    // Memoizes the per-type result so each base type in a hierarchy is scanned once,
    // regardless of how many derived types share it. The factory captures the annotated
    // 'type' local (the dictionary key parameter is ignored) so the DynamicallyAccessedMembers
    // contract flows without an unannotated-to-annotated assignment.
    [SuppressMessage("Major Code Smell", "S6612:The lambda parameter should be used instead of capturing arguments", Justification = "The factory deliberately reads the [DynamicallyAccessedMembers]-annotated 'type' local rather than the unannotated lambda parameter so the trimming contract flows into UsesServiceKeyAttribute.")]
    private static bool UsesServiceKeyAttributeCached([DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type type)
        => ReflectionCacheSet.Shared.Internal.ServiceKeyUsageByType.GetOrAdd(
            type,
            _ => UsesServiceKeyAttribute(type));

    // The parameters passed to a resolve, as an array so binding iterates without an enumerator. The configured and
    // default parameters are tried after them, kept apart so they need not be concatenated on each resolve.
    private static Parameter[] GetResolveParameters(IEnumerable<Parameter> parameters)
    {
        if (parameters is Parameter[] array)
        {
            return array;
        }

        // Most often, there will be no `parameters`, in which case we can avoid allocating.
        // Empty collections (e.g. the new empty array generated Func<T> factories pass on each call) take the same path.
        if (ReferenceEquals(ResolveRequest.NoParameters, parameters) || parameters is ICollection<Parameter> { Count: 0 })
        {
            return Array.Empty<Parameter>();
        }

        return parameters.ToArray();
    }

    private static bool AllowsCircularPropertyDependencies(IResolvePipelineBuilder pipelineBuilder)
    {
        foreach (var middleware in pipelineBuilder.Middleware)
        {
            if (middleware is PropertiesAutowiredMiddleware { AllowCircularDependencies: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Like <see cref="TrySupplyRequiredProperty"/>, except that the value is only checked for now. The property is set
    /// once the whole resolve has finished, when this instance is already shared, so it can close a cycle (issue #1380).
    /// </summary>
    private static bool TryDeferRequiredProperty(
        object instance,
        ResolveRequestContext context,
        Parameter[] parameters,
        InjectableProperty property)
    {
        foreach (var parameter in parameters)
        {
            // Named and positional parameters are skipped, as in TrySupplyRequiredProperty.
            if (parameter is NamedParameter || parameter is PositionalParameter)
            {
                continue;
            }

            if (parameter.GetType() == typeof(AutowiringParameter))
            {
                // Resolved directly, as in InjectableProperty.TrySupplyValue, rather than through a value provider.
                if (property.TryGetAutowiredRegistration(context, out var service, out var registration))
                {
                    DeferAutowiredProperty(instance, context, property.Property, service, registration);
                    return true;
                }

                continue;
            }

            if (property.CanSupplyValue(parameter, context, out var valueProvider))
            {
                DeferProperty(instance, context, property.Property, valueProvider);
                return true;
            }
        }

        return false;
    }

    // Each deferred property gets its own handler, so one that fails doesn't stop the others being set (issue #1547).
    // An activation that fails never completes its request, so none of them run if a later property can't be supplied.
    private static void DeferAutowiredProperty(object instance, ResolveRequestContext context, PropertyInfo property, Service service, ServiceRegistration registration)
        => context.RequestCompleting += (_, args) =>
            property.SetValue(instance, AutowiringParameter.ResolveValue(args.RequestContext, service, registration), null);

    private static void DeferProperty(object instance, ResolveRequestContext context, PropertyInfo property, Func<object?> valueProvider)
        => context.RequestCompleting += (_, _) => property.SetValue(instance, valueProvider(), null);

    private static bool TrySupplyRequiredProperty(
        object instance,
        IComponentContext context,
        Parameter[] parameters,
        InjectableProperty property)
    {
        foreach (var parameter in parameters)
        {
            if (parameter is NamedParameter || parameter is PositionalParameter)
            {
                // Skip Named and Positional parameters, because if someone uses 'value' as a
                // constructor parameter name, it would also match the property, and cause confusion.
                continue;
            }

            if (property.TrySupplyValue(instance, parameter, context))
            {
                return true;
            }
        }

        return false;
    }

    private void UseSingleConstructorActivation(IResolvePipelineBuilder pipelineBuilder, ConstructorBinder singleConstructor, bool deferRequiredProperties)
    {
        _singleConstructor = singleConstructor;

        if (singleConstructor.ParameterCount == 0)
        {
            ConfigureZeroParameterConstructorActivation(pipelineBuilder, singleConstructor, deferRequiredProperties);
            return;
        }

        ConfigureBoundSingleConstructorActivation(pipelineBuilder, singleConstructor, deferRequiredProperties);
    }

    /// <summary>
    /// Activate an instance in the provided context.
    /// </summary>
    /// <param name="context">Context in which to activate instances.</param>
    /// <param name="parameters">Parameters to the instance.</param>
    /// <param name="deferRequiredProperties">Whether required properties are set once the whole resolve has finished.</param>
    /// <returns>The activated instance.</returns>
    /// <remarks>
    /// The context parameter here should probably be ILifetimeScope in order to reveal Disposer,
    /// but will wait until implementing a concrete use case to make the decision.
    /// </remarks>
    private object ActivateInstance(IComponentContext context, IEnumerable<Parameter> parameters, bool deferRequiredProperties)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        CheckNotDisposed();

        var recordMetrics = AutofacMetrics.MetricsEnabled;
        ValueStopwatch instrumentationTimer = default;
        if (recordMetrics)
        {
            instrumentationTimer = ValueStopwatch.StartNew();
        }

        var resolveParameters = GetResolveParameters(parameters);

        var allBindings = GetAllBindings(_constructorBinders!, context, GetAllParameters(resolveParameters));

        var selectedBinding = ConstructorSelector.SelectConstructorBinding(allBindings, parameters);

        if (!selectedBinding.CanInstantiate)
        {
            throw new InvalidOperationException(string.Format(
                CultureInfo.CurrentCulture,
                ReflectionActivatorResources.ConstructorSelectorCannotSelectAnInvalidBinding,
                ConstructorSelector.GetType().Name));
        }

        var instance = selectedBinding.Instantiate();

        InjectProperties(instance, context, selectedBinding.SetsRequiredMembers, resolveParameters, deferRequiredProperties);

        if (recordMetrics)
        {
            AutofacMetrics.RecordReflectionActivation(_implementationType, instrumentationTimer.GetElapsedTime());
        }

        return instance;
    }

    private BoundConstructor[] GetAllBindings(ConstructorBinder[] availableConstructors, IComponentContext context, IEnumerable<Parameter> allParameters)
    {
        var boundConstructors = new BoundConstructor[availableConstructors.Length];
        var validBindings = availableConstructors.Length;

        for (var idx = 0; idx < availableConstructors.Length; idx++)
        {
            var bound = availableConstructors[idx].Bind(allParameters, context);

            boundConstructors[idx] = bound;

            if (!bound.CanInstantiate)
            {
                validBindings--;
            }
        }

        if (validBindings == 0)
        {
            throw new DependencyResolutionException(GetBindingFailureMessage(boundConstructors));
        }

        return boundConstructors;
    }

    // Binding through the public Bind, as a constructor selector requires, takes every parameter in one sequence.
    private Parameter[] GetAllParameters(Parameter[] resolveParameters)
    {
        if (resolveParameters.Length == 0)
        {
            return _defaultParameters;
        }

        var all = new Parameter[resolveParameters.Length + _defaultParameters.Length];
        resolveParameters.CopyTo(all, 0);
        _defaultParameters.CopyTo(all, resolveParameters.Length);
        return all;
    }

    private string GetBindingFailureMessage(BoundConstructor[] constructorBindings)
    {
        var reasons = new StringBuilder();

        foreach (var invalid in constructorBindings.Where(cb => !cb.CanInstantiate))
        {
            reasons.AppendLine();
            reasons.Append(invalid.Description);
        }

        if (ConstructorFinder is DefaultConstructorFinder)
        {
            // Simplify the text for the common default finder case (to make the message easier to understand).
            return string.Format(
                CultureInfo.CurrentCulture,
                ReflectionActivatorResources.NoConstructorsBindableDefaultBinder,
                _implementationType,
                reasons);
        }
        else
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                ReflectionActivatorResources.NoConstructorsBindable,
                ConstructorFinder,
                _implementationType,
                reasons);
        }
    }

    private void InjectProperties(object instance, IComponentContext context, bool setsRequiredMembers, Parameter[] resolveParameters, bool deferRequiredProperties)
    {
        if (!ShouldInjectProperties(setsRequiredMembers))
        {
            return;
        }

        // Only configured properties mark properties as set, so without any the default set can be read as is.
        var workingSetOfProperties = _defaultFoundPropertySet!;
        if (_configuredProperties.Length != 0)
        {
            workingSetOfProperties = (InjectablePropertyState[])workingSetOfProperties.Clone();
            ApplyConfiguredProperties(instance, context, workingSetOfProperties, deferRequiredProperties && !setsRequiredMembers);
        }

        if (!ShouldValidateRequiredProperties(setsRequiredMembers))
        {
            return;
        }

        ValidateRequiredProperties(instance, context, resolveParameters, workingSetOfProperties, deferRequiredProperties);
    }

    private bool HasAnyRequiredMembers()
    {
        var implementationType = _implementationType;

        return ReflectionCacheSet.Shared.Internal.HasRequiredMemberAttribute.GetOrAdd(
            implementationType,
            static t =>
            {
                // The RequiredMemberAttribute (may)* have Inherit = false on its AttributeUsage options,
                // so walk the tree.
                // (*): see `HasRequiredMemberAttribute` doc for why we dont really know much about the concrete attribute.
                for (var currentType = t; currentType is not null && currentType != typeof(object); currentType = currentType.BaseType)
                {
                    if (currentType.HasRequiredMemberAttribute())
                    {
                        return true;
                    }
                }

                return false;
            });
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2077:UnrecognizedReflectionPattern",
        Justification = "GetRuntimeProperties enumerates non-public properties as well, but Autofac's trim/AOT contract preserves only public properties (see ActivatorMemberTypes). The injectable set is filtered down to required members and explicitly-configured properties; non-public properties that the trimmer removes are not part of the supported (public) property-injection surface.")]
    private void InitializeInjectablePropertySet()
    {
        if (!_anyRequiredMembers && _configuredProperties.Length == 0)
        {
            return;
        }

        // Get the full set of properties.
        var actualProperties = _implementationType
            .GetRuntimeProperties()
            .Where(pi => pi.CanWrite)
            .ToList();

        _defaultFoundPropertySet = new InjectablePropertyState[actualProperties.Count];

        for (var idx = 0; idx < actualProperties.Count; idx++)
        {
            _defaultFoundPropertySet[idx] = new InjectablePropertyState(new InjectableProperty(actualProperties[idx]));
        }
    }

    private ConstructorBinder[] CreateConstructorBinders()
    {
        // Locate the possible constructors at container build time.
        var availableConstructors = ConstructorFinder.FindConstructors(_implementationType);

        if (availableConstructors.Length == 0)
        {
            throw new NoConstructorsFoundException(_implementationType, ConstructorFinder);
        }

        var binders = new ConstructorBinder[availableConstructors.Length];

        for (var idx = 0; idx < availableConstructors.Length; idx++)
        {
            binders[idx] = new ConstructorBinder(availableConstructors[idx]);
        }

        return binders;
    }

    private bool TryConfigureSingleConstructorActivation(IResolvePipelineBuilder pipelineBuilder, ConstructorBinder[] binders, bool deferRequiredProperties)
    {
        if (binders.Length == 1)
        {
            UseSingleConstructorActivation(pipelineBuilder, binders[0], deferRequiredProperties);
            return true;
        }

        if (ConstructorSelector is not IConstructorSelectorWithEarlyBinding earlyBindingSelector)
        {
            return false;
        }

        var matchedConstructor = earlyBindingSelector.SelectConstructorBinder(binders);
        if (matchedConstructor is null)
        {
            return false;
        }

        UseSingleConstructorActivation(pipelineBuilder, matchedConstructor, deferRequiredProperties);
        return true;
    }

    private void ConfigureZeroParameterConstructorActivation(IResolvePipelineBuilder pipelineBuilder, ConstructorBinder singleConstructor, bool deferRequiredProperties)
    {
        if (singleConstructor.GetConstructorInvoker() is null)
        {
            throw new NoConstructorsFoundException(_implementationType, ConstructorFinder);
        }

        // Fast-path to just create an instance. The invoker is read on each call, since the binder can replace it.
        pipelineBuilder.Use(ToString(), PipelinePhase.Activation, MiddlewareInsertionMode.EndOfPhase, (context, next) =>
        {
            CheckNotDisposed();

            var recordMetrics = AutofacMetrics.MetricsEnabled;
            ValueStopwatch instrumentationTimer = default;
            if (recordMetrics)
            {
                instrumentationTimer = ValueStopwatch.StartNew();
            }

            var instance = BoundConstructor.Instantiate(singleConstructor.Constructor, singleConstructor.GetConstructorInvoker()!, Array.Empty<BoundArgument>(), context: null);

            if (ShouldInjectProperties(singleConstructor.SetsRequiredMembers))
            {
                InjectProperties(instance, context, singleConstructor.SetsRequiredMembers, GetResolveParameters(context.Parameters), deferRequiredProperties);
            }

            context.Instance = instance;

            if (recordMetrics)
            {
                AutofacMetrics.RecordReflectionActivation(_implementationType, instrumentationTimer.GetElapsedTime());
            }

            next(context);
        });
    }

    private void ConfigureBoundSingleConstructorActivation(IResolvePipelineBuilder pipelineBuilder, ConstructorBinder singleConstructor, bool deferRequiredProperties)
    {
        pipelineBuilder.Use(ToString(), PipelinePhase.Activation, MiddlewareInsertionMode.EndOfPhase, (context, next) =>
        {
            CheckNotDisposed();

            var recordMetrics = AutofacMetrics.MetricsEnabled;
            ValueStopwatch instrumentationTimer = default;
            if (recordMetrics)
            {
                instrumentationTimer = ValueStopwatch.StartNew();
            }

            var resolveParameters = GetResolveParameters(context.Parameters);

            // Bind without a BoundConstructor; one is only needed to describe a failure.
            if (!singleConstructor.TryBindArguments(resolveParameters, _defaultParameters, context, out var arguments, out var failedParameter))
            {
                throw new DependencyResolutionException(GetBindingFailureMessage(new[] { BoundConstructor.ForBindFailure(singleConstructor, failedParameter) }));
            }

            // Read on each call, since the binder can replace it. Null only for an illegal parameter, which failed to bind.
            var instance = BoundConstructor.Instantiate(singleConstructor.Constructor, singleConstructor.GetConstructorInvoker()!, arguments, context);

            InjectProperties(instance, context, singleConstructor.SetsRequiredMembers, resolveParameters, deferRequiredProperties);

            context.Instance = instance;

            if (recordMetrics)
            {
                AutofacMetrics.RecordReflectionActivation(_implementationType, instrumentationTimer.GetElapsedTime());
            }

            next(context);
        });
    }

    private void ApplyConfiguredProperties(object instance, IComponentContext context, InjectablePropertyState[] workingSetOfProperties, bool deferRequiredProperties)
    {
        foreach (var configuredProperty in _configuredProperties)
        {
            for (var propIdx = 0; propIdx < workingSetOfProperties.Length; propIdx++)
            {
                ref var prop = ref workingSetOfProperties[propIdx];

                if (prop.Set)
                {
                    // Skip, already seen.
                    continue;
                }

                // A configured value for a required property is deferred like an autowired one (issue #1380).
                if (deferRequiredProperties
                    && prop.Property.IsRequired
                    && context is ResolveRequestContext requestContext
                    && prop.Property.CanSupplyValue(configuredProperty, context, out var valueProvider))
                {
                    DeferProperty(instance, requestContext, prop.Property.Property, valueProvider);
                    prop.Set = true;
                    break;
                }

                if (prop.Property.TrySupplyValue(instance, configuredProperty, context))
                {
                    prop.Set = true;
                    break;
                }
            }
        }
    }

    private bool ShouldValidateRequiredProperties(bool setsRequiredMembers)
        => _anyRequiredMembers && !setsRequiredMembers;

    private void ValidateRequiredProperties(
        object instance,
        IComponentContext context,
        Parameter[] resolveParameters,
        InjectablePropertyState[] workingSetOfProperties,
        bool deferRequiredProperties)
    {
        var failingRequiredProperties = deferRequiredProperties && context is ResolveRequestContext requestContext
            ? DeferRequiredProperties(instance, requestContext, resolveParameters, workingSetOfProperties)
            : FindUnresolvedRequiredProperties(instance, context, resolveParameters, workingSetOfProperties);

        if (failingRequiredProperties is not null)
        {
            throw new DependencyResolutionException(BuildRequiredPropertyResolutionMessage(failingRequiredProperties));
        }
    }

    /// <summary>
    /// For a registration allowing circular dependencies, checks that every required property can be supplied, so one
    /// that can't still fails the activation before the instance is cached, and sets them once the resolve has finished.
    /// </summary>
    private List<InjectableProperty>? DeferRequiredProperties(
        object instance,
        ResolveRequestContext context,
        Parameter[] resolveParameters,
        InjectablePropertyState[] workingSetOfProperties)
    {
        List<InjectableProperty>? failingRequiredProperties = null;

        for (var propIdx = 0; propIdx < workingSetOfProperties.Length; propIdx++)
        {
            var prop = workingSetOfProperties[propIdx];

            if (!ShouldAttemptRequiredPropertyPopulation(prop))
            {
                continue;
            }

            if (TryDeferRequiredProperty(instance, context, resolveParameters, prop.Property)
                || TryDeferRequiredProperty(instance, context, _defaultParameters, prop.Property))
            {
                continue;
            }

            failingRequiredProperties ??= new();
            failingRequiredProperties.Add(prop.Property);
        }

        return failingRequiredProperties;
    }

    private List<InjectableProperty>? FindUnresolvedRequiredProperties(
        object instance,
        IComponentContext context,
        Parameter[] resolveParameters,
        InjectablePropertyState[] workingSetOfProperties)
    {
        List<InjectableProperty>? failingRequiredProperties = null;

        for (var propIdx = 0; propIdx < workingSetOfProperties.Length; propIdx++)
        {
            var prop = workingSetOfProperties[propIdx];

            if (!ShouldAttemptRequiredPropertyPopulation(prop))
            {
                continue;
            }

            if (TryPopulateRequiredProperty(instance, context, resolveParameters, prop.Property))
            {
                continue;
            }

            failingRequiredProperties ??= new();
            failingRequiredProperties.Add(prop.Property);
        }

        return failingRequiredProperties;
    }

    private bool ShouldAttemptRequiredPropertyPopulation(InjectablePropertyState prop)
    {
        // Only unresolved required members participate in this pass.
        return _anyRequiredMembers && prop.Property.IsRequired && !prop.Set;
    }

    private bool TryPopulateRequiredProperty(
        object instance,
        IComponentContext context,
        Parameter[] resolveParameters,
        InjectableProperty property)
    {
        // Each property is visited once, so it isn't marked as set; the working set may be the shared default set.
        return TrySupplyRequiredProperty(instance, context, resolveParameters, property)
            || TrySupplyRequiredProperty(instance, context, _defaultParameters, property);
    }

    private bool ShouldInjectProperties(bool setsRequiredMembers)
    {
        if (_defaultFoundPropertySet is null)
        {
            return false;
        }

        return _configuredProperties.Length != 0 || !setsRequiredMembers;
    }

    private string BuildRequiredPropertyResolutionMessage(IReadOnlyList<InjectableProperty> failingRequiredProperties)
    {
        var propertyDescriptions = new StringBuilder();

        foreach (var failed in failingRequiredProperties)
        {
            propertyDescriptions.AppendLine();
            propertyDescriptions.Append(failed.Property.Name);
            propertyDescriptions.Append(" (");
            propertyDescriptions.Append(failed.Property.PropertyType.FullName);
            propertyDescriptions.Append(')');
        }

        return string.Format(
            CultureInfo.CurrentCulture,
            ReflectionActivatorResources.RequiredPropertiesCouldNotBeBound,
            _implementationType,
            propertyDescriptions);
    }

    /// <summary>
    /// Structure used to track whether or not we have set a property during activation.
    /// </summary>
    private struct InjectablePropertyState
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="InjectablePropertyState"/> struct.
        /// </summary>
        /// <param name="property">The property.</param>
        public InjectablePropertyState(InjectableProperty property)
        {
            Property = property;
            Set = false;
        }

        /// <summary>
        /// Gets the property.
        /// </summary>
        public InjectableProperty Property
        {
            get;
        }

        /// <summary>
        /// Gets or sets a value indicating whether this property has already been set.
        /// </summary>
        public bool Set
        {
            get; set;
        }
    }
}
