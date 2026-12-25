// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

internal sealed class RepoDecorator<T> : IRepo<T>
{
    public RepoDecorator(IRepo<T> decorated) => Decorated = decorated;

    public IRepo<T> Decorated
    {
        get;
    }
}
