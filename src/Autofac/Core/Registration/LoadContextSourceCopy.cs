// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of a registration source in a registry above it, which asks that same source
/// about only the services the scope looks up itself.
/// </summary>
/// <remarks>
/// The source runs against the scope's registrations, so what it returns belongs to the scope and is
/// released with it. Each source above gets its own copy, rather than all of them being asked through the
/// parent, so the scope's handling of nested lookups, retries, and failures applies to each source as it does
/// in the registry the source came from.
/// </remarks>
internal sealed class LoadContextSourceCopy : IRegistrationSource
{
    private readonly IRegistrationSource _source;
    private readonly LoadContextBoundary _boundary;

    /// <summary>
    /// The accessor the scope's registry last gave the copy, and the one the copy passes to its source in
    /// its place.
    /// </summary>
    private AccessorPair? _accessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextSourceCopy"/> class.
    /// </summary>
    /// <param name="source">The source in a registry above the scope.</param>
    /// <param name="boundary">Decides which services the scope looks up itself.</param>
    public LoadContextSourceCopy(IRegistrationSource source, LoadContextBoundary boundary)
    {
        _source = source;
        _boundary = boundary;
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => false;

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return _boundary.LooksUpInScope(service)
            ? KeepInScope(_source.RegistrationsFor(service, AccessorFor(registrationAccessor)))
            : Array.Empty<IComponentRegistration>();
    }

    /// <inheritdoc/>
    public override string ToString() => _source.ToString() ?? string.Empty;

    /// <summary>
    /// Gets the accessor to pass to the source: one that forwards to the registry's, and that no other copy
    /// shares.
    /// </summary>
    /// <param name="registrationAccessor">The accessor the scope's registry gave the copy.</param>
    /// <returns>An accessor that forwards to the registry's.</returns>
    /// <remarks>
    /// A source can keep what it made for each accessor it is given, as the open-generic source does, and one
    /// source can be registered at two levels above the scope. Each registry gives a source its own accessor,
    /// so each copy does too. The registry gives a new accessor for each lookup made before it is complete,
    /// and the copy follows it.
    /// </remarks>
    private Func<Service, IEnumerable<ServiceRegistration>> AccessorFor(Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        var current = Volatile.Read(ref _accessor);
        while (current is null || !ReferenceEquals(current.Given, registrationAccessor))
        {
            var replacement = new AccessorPair(registrationAccessor);
            var seen = Interlocked.CompareExchange(ref _accessor, replacement, current);
            current = ReferenceEquals(seen, current) ? replacement : seen;
        }

        return current.Passed;
    }

    private IEnumerable<IComponentRegistration> KeepInScope(IEnumerable<IComponentRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            yield return _boundary.KeepInScope(registration);
        }
    }

    /// <summary>
    /// An accessor the scope's registry gave the copy, and the one the copy passes to its source in its place.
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
