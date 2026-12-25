// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of an adapter in a registry above it, which keeps what the adapter makes for
/// the services the scope looks up itself in the scope.
/// </summary>
/// <remarks>
/// Every child scope runs the adapters above it against its own registrations, and the scopes below this one
/// run this copy, so it is an adapter as well. For a service the scope looks up itself, it asks the original
/// adapter rather than a copy above, so the results are kept in this scope rather than one above. For any
/// other service, it asks the adapter it copied, which may be a load-context scope's copy above that keeps
/// the results in that scope.
/// </remarks>
internal sealed class LoadContextAdapterCopy : IRegistrationSource
{
    private readonly IRegistrationSource _copied;
    private readonly IRegistrationSource _original;
    private readonly LoadContextBoundary _boundary;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextAdapterCopy"/> class.
    /// </summary>
    /// <param name="copied">The adapter in the registry above the scope.</param>
    /// <param name="boundary">Decides which services the scope looks up itself.</param>
    public LoadContextAdapterCopy(IRegistrationSource copied, LoadContextBoundary boundary)
    {
        _copied = copied;
        _boundary = boundary;

        var original = copied;
        while (original is LoadContextAdapterCopy above)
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
        return _boundary.LooksUpInScope(service)
            ? KeepInScope(_original.RegistrationsFor(service, registrationAccessor))
            : _copied.RegistrationsFor(service, registrationAccessor);
    }

    /// <inheritdoc/>
    public override string ToString() => _original.ToString() ?? string.Empty;

    private IEnumerable<IComponentRegistration> KeepInScope(IEnumerable<IComponentRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            yield return _boundary.KeepInScope(registration);
        }
    }
}
#endif
