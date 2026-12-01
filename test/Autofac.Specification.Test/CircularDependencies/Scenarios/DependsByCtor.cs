// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.CircularDependencies.Scenarios;

public class DependsByCtor
{
    public DependsByCtor(DependsByProp o)
    {
        Dep = o;
    }

    public DependsByProp Dep
    {
        get; private set;
    }
}
