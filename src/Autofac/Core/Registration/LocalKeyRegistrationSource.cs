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
    /// The accessor the copy gives its source in place of the scope's. A source that caches by accessor, as
    /// the open-generic source does, otherwise shares a registration between two copies of one source
    /// registered at two levels.
    /// </summary>
    private AccessorPair? _accessor;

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
            ? Bound(_inner.RegistrationsFor(service, AccessorFor(registrationAccessor)))
            : Array.Empty<IComponentRegistration>();
    }

    /// <inheritdoc/>
    public override string ToString() => _inner.ToString() ?? string.Empty;

    private Func<Service, IEnumerable<ServiceRegistration>> AccessorFor(Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        // The registry gives its sources a new accessor for each pass before it is complete, so a source
        // that caches by accessor sees the latest configuration, and the copy follows it.
        var current = Volatile.Read(ref _accessor);
        while (current is null || !ReferenceEquals(current.Given, registrationAccessor))
        {
            var replacement = new AccessorPair(registrationAccessor);
            var seen = Interlocked.CompareExchange(ref _accessor, replacement, current);
            current = ReferenceEquals(seen, current) ? replacement : seen;
        }

        return current.Passed;
    }

    private IEnumerable<IComponentRegistration> Bound(IEnumerable<IComponentRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            yield return _filter.Bound(registration);
        }
    }

    /// <summary>
    /// An accessor the scope's registry gave the copy, and the one the copy gives its source in its place.
    /// </summary>
    private sealed class AccessorPair
    {
        public AccessorPair(Func<Service, IEnumerable<ServiceRegistration>> given)
        {
            Given = given;
            Passed = Forward;
        }

        public Func<Service, IEnumerable<ServiceRegistration>> Given
        {
            get;
        }

        public Func<Service, IEnumerable<ServiceRegistration>> Passed
        {
            get;
        }

        // An instance method, so each pair's delegate compares unequal to another's, as each registry's does.
        private IEnumerable<ServiceRegistration> Forward(Service service) => Given(service);
    }
}
#endif
