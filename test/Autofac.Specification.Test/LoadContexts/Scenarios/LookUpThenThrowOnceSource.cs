// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Looks up <see cref="IEnumerable{T}"/> of <see cref="object"/> when queried for it. The first time it
/// then throws, and after that it provides an empty one.
/// </summary>
internal sealed class LookUpThenThrowOnceSource : IRegistrationSource
{
    private int _queries;

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: var type } || type != typeof(IEnumerable<object>))
        {
            return Array.Empty<IComponentRegistration>();
        }

        var found = registrationAccessor(service).Count();
        if (Interlocked.Increment(ref _queries) == 1)
        {
            throw new InvalidOperationException(found.ToString(CultureInfo.InvariantCulture));
        }

        return new[] { RegistrationBuilder.ForDelegate<IEnumerable<object>>((c, p) => Array.Empty<object>()).CreateRegistration() };
    }
}
