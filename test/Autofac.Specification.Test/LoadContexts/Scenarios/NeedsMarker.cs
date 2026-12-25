// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

internal sealed class NeedsMarker<T>
{
    public NeedsMarker(Marker marker) => Marker = marker;

    public Marker Marker
    {
        get;
    }
}
