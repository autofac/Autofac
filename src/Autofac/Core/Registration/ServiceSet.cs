// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// The services a closed registration exposes, compared by value, so a source can tell two bindings
/// of one implementation type apart.
/// </summary>
internal readonly struct ServiceSet : IEquatable<ServiceSet>
{
    private readonly Service[] _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceSet"/> struct.
    /// </summary>
    /// <param name="services">The services, in the order the source binds them.</param>
    public ServiceSet(Service[] services) => _services = services;

    /// <summary>
    /// Gets the types of the services in this set.
    /// </summary>
    internal IEnumerable<Type> ServiceTypes
    {
        get
        {
            foreach (var service in _services)
            {
                if (service is IServiceWithType serviceWithType)
                {
                    yield return serviceWithType.ServiceType;
                }
            }
        }
    }

    /// <inheritdoc/>
    public bool Equals(ServiceSet other)
    {
        if (_services.Length != other._services.Length)
        {
            return false;
        }

        for (var i = 0; i < _services.Length; i++)
        {
            if (!_services[i].Equals(other._services[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ServiceSet other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var service in _services)
        {
            hash = unchecked((hash * 31) + service.GetHashCode());
        }

        return hash;
    }
}
