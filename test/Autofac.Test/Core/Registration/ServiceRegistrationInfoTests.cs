// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Test.Scenarios.RegistrationSources;

namespace Autofac.Test.Core.Registration;

public sealed class ServiceRegistrationInfoTests
{
    [Fact]
    public void DequeueNextSource_StackOfSources()
    {
        var first = new ObjectRegistrationSource();
        var second = new ObjectRegistrationSource();
        var sources = new Stack<IRegistrationSource>();
        sources.Push(first);
        sources.Push(second);
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));

        info.BeginInitialization(sources);

        Assert.Same(second, info.DequeueNextSource(out _));
        Assert.Same(first, info.DequeueNextSource(out _));
        Assert.False(info.HasSourcesToQuery);
    }

    [Fact]
    public void ImplementationsToList_ImplementationOrder()
    {
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        var default1 = Registration();
        var default2 = Registration();
        var fromSource = Registration();
        var preserved = Registration();
        var fixedRegistration = Registration(RegistrationOptions.Fixed);

        info.AddImplementation(default1, preserveDefaults: false, originatedFromSource: false);
        info.AddImplementation(preserved, preserveDefaults: true, originatedFromSource: false);
        info.AddImplementation(fromSource, preserveDefaults: true, originatedFromSource: true);
        info.AddImplementation(default2, preserveDefaults: false, originatedFromSource: false);
        info.AddImplementation(fixedRegistration, preserveDefaults: false, originatedFromSource: false);
        info.BeginInitialization(Array.Empty<IRegistrationSource>());
        info.CompleteInitialization();

        var expected = new[] { fixedRegistration, default2, default1, fromSource, preserved };
        Assert.Equal(expected, info.Implementations);
        Assert.Equal(expected, info.ImplementationsToList(0, static (_, r) => r));
    }

    private static IComponentRegistration Registration(RegistrationOptions options = RegistrationOptions.None)
    {
        var builder = RegistrationBuilder.ForType<object>();
        builder.RegistrationData.Options = options;
        return builder.CreateRegistration();
    }
}
