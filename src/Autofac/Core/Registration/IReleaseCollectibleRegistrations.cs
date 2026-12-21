// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// A registration source that caches closed registrations for collectible services and can drop
/// those entries when a load-context scope ends.
/// </summary>
internal interface IReleaseCollectibleRegistrations
{
    /// <summary>
    /// Drops cached registrations whose types come from <paramref name="loadContext"/>.
    /// </summary>
    /// <param name="loadContext">The load context that is ending.</param>
    void ReleaseCollectibleRegistrations(AssemblyLoadContext loadContext);
}
#endif
