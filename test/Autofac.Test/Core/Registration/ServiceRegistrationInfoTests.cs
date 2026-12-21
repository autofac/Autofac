// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Test.Scenarios.RegistrationSources;

namespace Autofac.Test.Core.Registration;

[SuppressMessage("CA2000", "CA2000", Justification = "The service info holds the registrations for the duration of the test.")]
public sealed class ServiceRegistrationInfoTests
{
    [Fact]
    public void BeginReinitialization_InitializedCompositeOnly()
    {
        var info = InitializedCompositeInfo();
        info.RequireReinitializationAfterIsolatedLookup();

        info.BeginReinitialization();

        Assert.False(info.IsInitialized);
        Assert.False(info.RequiresReinitialization);
        info.BeginInitialization(Array.Empty<IRegistrationSource>());
        info.CompleteInitialization();
        Assert.True(info.HasImplementations);
    }

    [Fact]
    public void DequeueNextSource_MoreSourcesThanTheLimit()
    {
        // Issue #1500: the cursor is a ushort, so it must throw rather than wrap to the first source.
        var source = new ObjectRegistrationSource();
        var sources = Enumerable.Repeat<IRegistrationSource>(source, ushort.MaxValue + 1).ToArray();
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        info.BeginInitialization(sources);
        for (var i = 0; i < ushort.MaxValue; i++)
        {
            info.DequeueNextSource(out _);
        }

        Assert.Throws<OverflowException>(() => info.DequeueNextSource(out _));
    }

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

    [Fact]
    public void RequeueInterruptedSource_MiddlewareAtNestedBuildSet()
    {
        // Issue #1500: both recovery values share one lazily created state, so neither may replace it.
        var source = new ObjectRegistrationSource();
        var middleware = new ResolvePipelineBuilder(PipelineType.Service);
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        info.BeginInitialization(new IRegistrationSource[] { new ObjectRegistrationSource() });

        info.MiddlewareAtNestedBuild = middleware;
        info.RequeueInterruptedSource(source, 2);

        Assert.Same(middleware, info.MiddlewareAtNestedBuild);
        Assert.Same(source, info.DequeueNextSource(out var alreadyAdded));
        Assert.Equal(2, alreadyAdded);
    }

    [Fact]
    public void RequireReinitializationAfterIsolatedLookup_InitializedCompositeOnly()
    {
        // Issue #1541: the current isolated lookup still reads the initialized composite, and the
        // next lookup must initialize the service again so it can ask per-scope sources.
        var info = InitializedCompositeInfo();

        info.RequireReinitializationAfterIsolatedLookup();

        Assert.True(info.IsInitialized);
        Assert.True(info.RequiresReinitialization);
        Assert.True(info.HasImplementations);
        Assert.False(info.TryDiscard());
    }

    [Fact]
    public void RequireReinitializationAfterIsolatedLookup_InitializedWithOtherImplementations()
    {
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        var fixedRegistration = Registration(RegistrationOptions.Fixed);
        var other = Registration();
        info.AddImplementation(fixedRegistration, preserveDefaults: false, originatedFromSource: false);
        info.AddImplementation(other, preserveDefaults: false, originatedFromSource: false);
        info.BeginInitialization(Array.Empty<IRegistrationSource>());
        info.CompleteInitialization();

        info.RequireReinitializationAfterIsolatedLookup();

        Assert.False(info.RequiresReinitialization);
        Assert.False(info.TryDiscard());
    }

    [Fact]
    public void TryDiscard_InitializedCompositeOnly()
    {
        // Issue #1541: dropping an initialized composite loses a registration sources cannot rebuild.
        var info = InitializedCompositeInfo();

        Assert.False(info.TryDiscard());
        Assert.True(info.HasImplementations);
    }

    [Fact]
    public void TryDiscard_InitializedWithNoImplementations()
    {
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        info.BeginInitialization(Array.Empty<IRegistrationSource>());
        info.CompleteInitialization();

        Assert.True(info.TryDiscard());
    }

    [Fact]
    public void TryDiscard_UninitializedCompositeOnly()
    {
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        var fixedRegistration = Registration(RegistrationOptions.Fixed);
        info.AddImplementation(fixedRegistration, preserveDefaults: false, originatedFromSource: false);

        Assert.False(info.TryDiscard());
    }

    private static ServiceRegistrationInfo InitializedCompositeInfo()
    {
        var info = new ServiceRegistrationInfo(new TypedService(typeof(object)));
        var fixedRegistration = Registration(RegistrationOptions.Fixed);
        info.AddImplementation(fixedRegistration, preserveDefaults: false, originatedFromSource: false);
        info.BeginInitialization(Array.Empty<IRegistrationSource>());
        info.CompleteInitialization();
        return info;
    }

    private static IComponentRegistration Registration(RegistrationOptions options = RegistrationOptions.None)
    {
        var builder = RegistrationBuilder.ForType<object>();
        builder.RegistrationData.Options = options;
        return builder.CreateRegistration();
    }
}
