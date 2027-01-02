// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Linq.Expressions;
using System.Reflection;
#if NET
using System.Reflection.Emit;
#endif
using System.Runtime.CompilerServices;

using Autofac.Util;

namespace Autofac.Core.Activators.Reflection;

/// <summary>
/// Provides the functionality to bind a single constructor at resolve time.
/// </summary>
public class ConstructorBinder
{
    private static readonly Func<ConstructorInfo, Func<object?[], object>> _factoryBuilder = GetConstructorInvoker;

    // The cache entry of a constructor whose invoker is not compiled yet. Without it, the first call could not tell
    // that from an entry cleared for an unloading load context, which must stay cleared. Never called.
    private static readonly Func<object?[], object> _notCompiled = static _ => throw new InvalidOperationException();

    // Null when the invoker was compiled before this binder was created, as for most registrations in child scopes.
#if NET9_0_OR_GREATER
    private readonly Lock? _compileLock;
#else
    private readonly object? _compileLock;
#endif

    private readonly ParameterInfo[] _constructorArgs;
    private readonly ParameterInfo? _illegalParameter;
    private Func<object?[], object>? _factory;

    // The service each argument autowires to, created on first bind rather than on every bind. Not in the
    // constructor: binders for registrations in short-lived child scopes are often never bound.
    private TypedService[]? _argumentServices;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConstructorBinder"/> class.
    /// </summary>
    /// <param name="constructorInfo">The constructor.</param>
    public ConstructorBinder(ConstructorInfo constructorInfo)
    {
        Constructor = constructorInfo ?? throw new ArgumentNullException(nameof(constructorInfo));
        _constructorArgs = constructorInfo.GetParameters();

        SetsRequiredMembers = constructorInfo.HasSetsRequiredMembersAttribute();

        // If any of the parameters are unsafe, do not create an invoker, and store the parameter
        // that broke the rule.
        _illegalParameter = DetectIllegalParameter(_constructorArgs);

        if (_illegalParameter is null)
        {
            var factoryCache = ReflectionCacheSet.Shared.Internal.ConstructorBinderFactory;

            // Compiling waits for the first call, so components that are never resolved don't pay for it (#1558).
            _factory = CanEmitConstructorInvoker(constructorInfo, _constructorArgs)
                ? factoryCache.GetOrAdd(constructorInfo, _notCompiled)
                : factoryCache.GetOrAdd(constructorInfo, _factoryBuilder);

            if (ReferenceEquals(_factory, _notCompiled))
            {
                _compileLock = new();
                _factory = InvokeFirst;
            }
        }
    }

    /// <summary>
    /// Gets the constructor this binder is responsible for binding.
    /// </summary>
    public ConstructorInfo Constructor
    {
        get;
    }

    /// <summary>
    /// Gets a value indicating whether the constructor has the SetsRequiredMembers attribute,
    /// indicating we can skip population of required properties.
    /// </summary>
    public bool SetsRequiredMembers
    {
        get;
    }

    /// <summary>
    /// Gets the set of parameters to bind against.
    /// </summary>
    public IReadOnlyList<ParameterInfo> Parameters => _constructorArgs;

    /// <summary>
    /// Gets the number of parameters.
    /// </summary>
    public int ParameterCount => _constructorArgs.Length;

    // Never null; Convert.ChangeType definitely exists.
    private static MethodInfo ChangeTypeMethod => typeof(Convert).GetRuntimeMethod(nameof(Convert.ChangeType), new[] { typeof(object), typeof(Type) })!;

    /// <summary>
    /// Binds the set of parameters to the constructor. <see cref="BoundConstructor.CanInstantiate"/> indicates success.
    /// </summary>
    /// <param name="availableParameters">The set of all parameters.</param>
    /// <param name="context">The current component context.</param>
    /// <returns>The bind result.</returns>
    public BoundConstructor Bind(IEnumerable<Parameter> availableParameters, IComponentContext context)
    {
        if (availableParameters is null)
        {
            throw new ArgumentNullException(nameof(availableParameters));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (_constructorArgs.Length == 0)
        {
            // No args, auto-bind with an empty value-retriever array to avoid the allocation.
            return BoundConstructor.ForBindSuccess(this, _factory!, Array.Empty<Func<object?>>());
        }

        // Iterate an array; foreach over IEnumerable<T> would allocate an enumerator per constructor argument.
        var parameters = availableParameters as Parameter[] ?? availableParameters.ToArray();

        return TryBindArguments(parameters, Array.Empty<Parameter>(), context, out var arguments, out var failedParameter)
            ? new BoundConstructor(this, _factory!, arguments, context)
            : BoundConstructor.ForBindFailure(this, failedParameter);
    }

    /// <summary>
    /// Binds the parameters to the arguments of a constructor that has at least one, without creating a <see cref="BoundConstructor"/>.
    /// </summary>
    /// <param name="parameters">The parameters to try first.</param>
    /// <param name="defaultParameters">The parameters to try after <paramref name="parameters"/>.</param>
    /// <param name="context">The current component context.</param>
    /// <param name="arguments">The bound arguments, on success.</param>
    /// <param name="failedParameter">The first parameter that could not be bound, on failure.</param>
    /// <returns>True if every argument was bound; otherwise, false.</returns>
    internal bool TryBindArguments(
        Parameter[] parameters,
        Parameter[] defaultParameters,
        IComponentContext context,
        [NotNullWhen(returnValue: true)] out BoundArgument[]? arguments,
        [NotNullWhen(returnValue: false)] out ParameterInfo? failedParameter)
    {
        arguments = null;

        if (_illegalParameter is not null)
        {
            failedParameter = _illegalParameter;
            return false;
        }

        var constructorArgs = _constructorArgs;

        // Concurrent first binds may each create the services; any of the results is equivalent.
        var argumentServices = _argumentServices ??= CreateArgumentServices(constructorArgs);

        // Bind the first argument before allocating, so a candidate constructor that fails on it allocates nothing.
        if (!TryBindArgument(parameters, defaultParameters, constructorArgs[0], argumentServices[0], context, out var firstArgument))
        {
            failedParameter = constructorArgs[0];
            return false;
        }

        var bound = new BoundArgument[constructorArgs.Length];
        bound[0] = firstArgument;

        for (var idx = 1; idx < constructorArgs.Length; idx++)
        {
            if (!TryBindArgument(parameters, defaultParameters, constructorArgs[idx], argumentServices[idx], context, out bound[idx]))
            {
                failedParameter = constructorArgs[idx];
                return false;
            }
        }

        arguments = bound;
        failedParameter = null;
        return true;
    }

    /// <summary>
    /// Get the constructor factory delegate.
    /// </summary>
    /// <remarks>Will return null if the constructor contains an invalid parameter.</remarks>
    /// <returns>
    /// A delegate that can be used to invoke the constructor, or <see langword="null"/> if the constructor is invalid.
    /// </returns>
    internal Func<object?[], object>? GetConstructorInvoker()
    {
        return _factory;
    }

    /// <summary>
    /// Compiles the constructor's invoker now rather than on its first call, unless that already happened.
    /// </summary>
    internal void CompileInvoker()
    {
        // Bound to this binder only while it is InvokeFirst.
        if (!ReferenceEquals(_factory?.Target, this))
        {
            return;
        }

        // Compiling is slow, so concurrent first calls wait for one compilation, then find its result in the cache. Two
        // binders for one constructor can still both compile, and either result works. The constructor itself runs
        // outside the lock, because it can resolve other components.
        lock (_compileLock!)
        {
            var factoryCache = ReflectionCacheSet.Shared.Internal.ConstructorBinderFactory;

            if (!factoryCache.TryGetValue(Constructor, out var invoker) || ReferenceEquals(invoker, _notCompiled))
            {
                invoker = _factoryBuilder(Constructor);

                // An update, never an add, so an entry cleared for an unloading load context stays cleared.
                factoryCache.TryUpdate(Constructor, invoker, _notCompiled);
            }

            _factory = invoker;
        }
    }

    private static TypedService[] CreateArgumentServices(ParameterInfo[] constructorArgs)
    {
        var services = new TypedService[constructorArgs.Length];
        for (var idx = 0; idx < constructorArgs.Length; idx++)
        {
            services[idx] = new TypedService(constructorArgs[idx].ParameterType);
        }

        return services;
    }

    // Taking the two parameter sets separately saves concatenating them on each resolve.
    private static bool TryBindArgument(Parameter[] parameters, Parameter[] defaultParameters, ParameterInfo pi, TypedService argumentService, IComponentContext context, out BoundArgument argument)
        => (parameters.Length != 0 && TryBindArgument(parameters, pi, argumentService, context, out argument))
            || TryBindArgument(defaultParameters, pi, argumentService, context, out argument);

    // Not inlined: the JIT would otherwise inline every parameter check into Bind, spilling its loop to the stack.
    // Measured on net10.0; rerun MultiConstructorBenchmark.OneValidCtorOneFailingOnFirstArg when revisiting this.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryBindArgument(Parameter[] parameters, ParameterInfo pi, TypedService argumentService, IComponentContext context, out BoundArgument argument)
    {
        foreach (var param in parameters)
        {
            // Bind autowired arguments to their registration directly rather than through a delegate. Only the exact
            // type qualifies, since a subclass may override CanSupplyValue.
            if (param.GetType() == typeof(AutowiringParameter))
            {
                if (AutowiringParameter.TryGetServiceRegistration(pi, context, argumentService, out var service, out var implementation))
                {
                    argument = new BoundArgument(service, implementation);
                    return true;
                }
            }
            else if (param.CanSupplyValue(pi, context, out var valueRetriever))
            {
                argument = new BoundArgument(valueRetriever);
                return true;
            }
        }

        argument = default;
        return false;
    }

    private static Func<object?[], object> GetConstructorInvoker(ConstructorInfo constructorInfo)
    {
        var paramsInfo = constructorInfo.GetParameters();

#if NET
        // Emitting IL costs less than compiling an expression. Expression.Compile emits IL under the same condition,
        // so no runtime runs emitted IL that did not already. netstandard2.0 has no DynamicMethod, and older Mono
        // reports dynamic code as supported where DynamicMethod throws, so the netstandard builds keep the expression.
        if (RuntimeFeature.IsDynamicCodeSupported && CanEmitConstructorInvoker(constructorInfo, paramsInfo))
        {
            return EmitConstructorInvoker(constructorInfo, paramsInfo);
        }
#endif

        var parametersExpression = Expression.Parameter(typeof(object[]), "args");
        var argumentsExpression = new Expression[paramsInfo.Length];

        for (var paramIndex = 0; paramIndex < paramsInfo.Length; paramIndex++)
        {
            var indexExpression = Expression.Constant(paramIndex);
            var parameterType = paramsInfo[paramIndex].ParameterType;

            var parameterIndexExpression = Expression.ArrayIndex(parametersExpression, indexExpression);

            var convertExpression = parameterType.IsPrimitive
                ? Expression.Convert(ConvertPrimitiveType(parameterIndexExpression, parameterType), parameterType)
                : Expression.Convert(parameterIndexExpression, parameterType);

            if (!parameterType.IsValueType)
            {
                argumentsExpression[paramIndex] = convertExpression;
                continue;
            }

            var nullConditionExpression = Expression.Equal(
                parameterIndexExpression, Expression.Constant(null));
            argumentsExpression[paramIndex] = Expression.Condition(
                nullConditionExpression, Expression.Default(parameterType), convertExpression);
        }

        var newExpression = Expression.New(constructorInfo, argumentsExpression);
        var lambdaExpression = Expression.Lambda<Func<object?[], object>>(newExpression, parametersExpression);

        return lambdaExpression.Compile();
    }

    // Only constructors the expression compiles, so on every target these are the ones that can wait for the first
    // call. The others, such as static constructors and those of value types, go to the expression path, which rejects
    // them while the container builds, as it always has.
    private static bool CanEmitConstructorInvoker(ConstructorInfo constructorInfo, ParameterInfo[] paramsInfo)
    {
        if (constructorInfo.IsStatic
            || (constructorInfo.CallingConvention & CallingConventions.VarArgs) != 0
            || constructorInfo.DeclaringType is not { IsClass: true, IsAbstract: false, ContainsGenericParameters: false })
        {
            return false;
        }

        foreach (var parameter in paramsInfo)
        {
#if NET
            if (parameter.ParameterType.IsFunctionPointer)
#else
            // Type.IsFunctionPointer needs .NET 8. Other than object, only a function pointer is a class without a base
            // type here, because pointers and references are illegal parameters.
            if (parameter.ParameterType is { IsClass: true, BaseType: null } type && type != typeof(object))
#endif
            {
                return false;
            }
        }

        return true;
    }

#if NET
    // Does what the compiled expression does: converts primitives with Convert.ChangeType and turns null into the
    // default for value types.
    [RequiresDynamicCode("Emits a method at runtime.")]
    private static Func<object?[], object> EmitConstructorInvoker(ConstructorInfo constructorInfo, ParameterInfo[] paramsInfo)
    {
        // Without an owner, creating the delegate compiles the method. With one, the method compiles when it is called,
        // and a delegate created before that calls through a stub for as long as it lives. Skipping visibility checks
        // lets it call non-public constructors.
        var method = new DynamicMethod(
            constructorInfo.DeclaringType!.Name,
            typeof(object),
            new[] { typeof(object), typeof(object?[]) },
            restrictedSkipVisibility: true);

        var il = method.GetILGenerator();

        for (var paramIndex = 0; paramIndex < paramsInfo.Length; paramIndex++)
        {
            var parameterType = paramsInfo[paramIndex].ParameterType;

            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldc_I4, paramIndex);
            il.Emit(OpCodes.Ldelem_Ref);

            if (!parameterType.IsValueType)
            {
                il.Emit(OpCodes.Castclass, parameterType);
                continue;
            }

            var notNull = il.DefineLabel();
            var converted = il.DefineLabel();
            var defaultValue = il.DeclareLocal(parameterType);

            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue, notNull);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ldloca, defaultValue);
            il.Emit(OpCodes.Initobj, parameterType);
            il.Emit(OpCodes.Ldloc, defaultValue);
            il.Emit(OpCodes.Br, converted);

            il.MarkLabel(notNull);
            if (parameterType.IsPrimitive)
            {
                il.Emit(OpCodes.Ldtoken, parameterType);
                il.Emit(OpCodes.Call, typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle))!);
                il.Emit(OpCodes.Call, ChangeTypeMethod);
            }

            il.Emit(OpCodes.Unbox_Any, parameterType);
            il.MarkLabel(converted);
        }

        il.Emit(OpCodes.Newobj, constructorInfo);
        il.Emit(OpCodes.Ret);

        // Bound to a target, which the method ignores: a delegate to an unbound static method shuffles its arguments on
        // every call.
        return method.CreateDelegate<Func<object?[], object>>(constructorInfo);
    }
#endif

    private static MethodCallExpression ConvertPrimitiveType(Expression valueExpression, Type conversionType)
        => Expression.Call(ChangeTypeMethod, valueExpression, Expression.Constant(conversionType));

    private static ParameterInfo? DetectIllegalParameter(ParameterInfo[] constructorArgs)
    {
        for (var idx = 0; idx < constructorArgs.Length; idx++)
        {
            var arg = constructorArgs[idx].ParameterType;
            if (arg.IsPointer || arg.IsByRef)
            {
                // Boo.
                return constructorArgs[idx];
            }
        }

        return null;
    }

    // The invoker until it is compiled. A BoundConstructor created before that can still call it afterward.
    private object InvokeFirst(object?[] args)
    {
        CompileInvoker();
        return _factory!(args);
    }
}
