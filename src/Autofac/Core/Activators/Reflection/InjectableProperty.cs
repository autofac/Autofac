// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;

using Autofac.Util;

namespace Autofac.Core.Activators.Reflection;

/// <summary>
/// Holds an instance of a known property on a type instantiated by the <see cref="ReflectionActivator"/>.
/// </summary>
internal sealed class InjectableProperty
{
    private readonly ParameterInfo _setterParameter;
    private TypedService? _service;

    /// <summary>
    /// Initializes a new instance of the <see cref="InjectableProperty"/> class.
    /// </summary>
    /// <param name="prop">The property info.</param>
    public InjectableProperty(PropertyInfo prop)
    {
        Property = prop;

        _setterParameter = prop.SetMethod!.GetParameters()[0];

        IsRequired = prop.HasRequiredMemberAttribute();
    }

    /// <summary>
    /// Gets the underlying property.
    /// </summary>
    public PropertyInfo Property
    {
        get;
    }

    /// <summary>
    /// Gets a value indicating whether this field is marked as required.
    /// </summary>
    public bool IsRequired
    {
        get;
    }

    /// <summary>
    /// Try and supply a value for this property using the given parameter.
    /// </summary>
    /// <param name="instance">The object instance.</param>
    /// <param name="p">The parameter that may provide the value.</param>
    /// <param name="context">The component context.</param>
    /// <returns>True if the parameter could provide a value, and the property was set. False otherwise.</returns>
    public bool TrySupplyValue(object instance, Parameter p, IComponentContext context)
    {
        // Resolve autowired values directly rather than through a value provider delegate.
        // Subclasses of AutowiringParameter may override CanSupplyValue, so they take the general path.
        if (p.GetType() == typeof(AutowiringParameter))
        {
            _service ??= new TypedService(_setterParameter.ParameterType);
            if (!AutowiringParameter.TryGetServiceRegistration(_setterParameter, context, _service, out var service, out var registration))
            {
                return false;
            }

            Property.SetValue(instance, AutowiringParameter.ResolveValue(context, service, registration), null);

            return true;
        }

        if (p.CanSupplyValue(_setterParameter, context, out var vp))
        {
            Property.SetValue(instance, vp(), null);

            return true;
        }

        return false;
    }

    /// <summary>
    /// Find the registration that would supply this property's value by autowiring.
    /// </summary>
    /// <param name="context">The component context.</param>
    /// <param name="service">The service that supplies the value.</param>
    /// <param name="registration">The registration for <paramref name="service"/>.</param>
    /// <returns>True if a registration was found. False otherwise.</returns>
    public bool TryGetAutowiredRegistration(IComponentContext context, out Service service, out ServiceRegistration registration)
    {
        _service ??= new TypedService(_setterParameter.ParameterType);
        return AutowiringParameter.TryGetServiceRegistration(_setterParameter, context, _service, out service, out registration);
    }

    /// <summary>
    /// Check whether the given parameter can supply a value for this property, without creating the value yet.
    /// </summary>
    /// <param name="p">The parameter that may provide the value.</param>
    /// <param name="context">The component context.</param>
    /// <param name="valueProvider">Creates the value when called.</param>
    /// <returns>True if the parameter can provide a value. False otherwise.</returns>
    public bool CanSupplyValue(Parameter p, IComponentContext context, [NotNullWhen(true)] out Func<object?>? valueProvider)
        => p.CanSupplyValue(_setterParameter, context, out valueProvider);
}
