// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A contravariant service, so a handler of a base type handles a derived type too.
/// </summary>
/// <typeparam name="T">The type handled.</typeparam>
internal interface IHandler<in T>
{
}
