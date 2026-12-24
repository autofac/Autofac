// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of an adapter above it, which keeps what the adapter makes for a service
/// the scope handles itself in the scope.
/// </summary>
/// <remarks>
/// The scope copies each adapter for the scopes below it, as any child scope does, so this source is itself
/// an adapter. For any other service it asks the source it wraps, which may belong to a load-context scope above.
/// </remarks>
internal sealed class LocalKeyAdapterSource : IRegistrationSource
{
    private readonly IRegistrationSource _wrapped;
    private readonly IRegistrationSource _original;
    private readonly LoadContextKeyFilter _filter;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalKeyAdapterSource"/> class.
    /// </summary>
    /// <param name="wrapped">The adapter above the scope.</param>
    /// <param name="filter">Decides which services the scope handles itself.</param>
    public LocalKeyAdapterSource(IRegistrationSource wrapped, LoadContextKeyFilter filter)
    {
        _wrapped = wrapped;
        _filter = filter;

        // A scope above bounds only the services it handles itself, which are not this scope's.
        var original = wrapped;
        while (original is LocalKeyAdapterSource above)
        {
            original = above._original;
        }

        _original = original;
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => true;

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return _filter.IsLocal(service)
            ? Bound(_original.RegistrationsFor(service, registrationAccessor))
            : _wrapped.RegistrationsFor(service, registrationAccessor);
    }

    /// <inheritdoc/>
    public override string ToString() => _original.ToString() ?? string.Empty;

    private IEnumerable<IComponentRegistration> Bound(IEnumerable<IComponentRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            yield return _filter.Bound(registration);
        }
    }
}
#endif
