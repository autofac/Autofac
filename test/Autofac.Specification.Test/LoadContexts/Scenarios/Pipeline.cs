// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

internal sealed class Pipeline
{
    public Pipeline(int widgets) => Widgets = widgets;

    public int Widgets
    {
        get;
    }
}
