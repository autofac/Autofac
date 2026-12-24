// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

internal sealed class Widget : IWidget
{
    public Widget(string name) => Name = name;

    public string Name
    {
        get;
    }
}
