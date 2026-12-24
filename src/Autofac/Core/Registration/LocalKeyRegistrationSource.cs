// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of a registration source above it, which the scope asks only about the
/// services it handles itself.
/// </summary>
internal sealed class LocalKeyRegistrationSource : IRegistrationSource
{
    private readonly IRegistrationSource _inner;
    private readonly LoadContextKeyFilter _filter;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalKeyRegistrationSource"/> class.
    /// </summary>
    /// <param name="inner">The source above the scope.</param>
    /// <param name="filter">Decides which services the scope handles itself.</param>
    public LocalKeyRegistrationSource(IRegistrationSource inner, LoadContextKeyFilter filter)
    {
        _inner = inner;
        _filter = filter;
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => false;

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return _filter.IsLocal(service)
            ? Bound(_inner.RegistrationsFor(service, registrationAccessor))
            : Array.Empty<IComponentRegistration>();
    }

    /// <inheritdoc/>
    public override string ToString() => _inner.ToString() ?? string.Empty;

    private IEnumerable<IComponentRegistration> Bound(IEnumerable<IComponentRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            yield return _filter.Bound(registration);
        }
    }
}
#endif
