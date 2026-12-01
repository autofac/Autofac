// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Registration;

/// <summary>
/// Tests to verify registration ordering and resolution when used in conjunction with
/// preserving existing registration defaults.
/// </summary>
public class DefaultRegistrationTests
{
    [Fact]
    public void ContainerScopeComplexConsumerServicesResolve()
    {
        // This is an all-around "integration test" with property injection,
        // constructor injection, different service types, some overrides, etc.
        // all in one - just to see it all working together.
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        builder.Register(c => 7);
        builder.Register(c => 8).PreserveExistingDefaults();
        var obj = new object();
        builder.RegisterInstance(obj);
        builder.Register(c => new object());

        builder.RegisterType<ComplexConsumer>().PropertiesAutowired();

        var container = builder.Build();
        var consumer = container.Resolve<ComplexConsumer>();
        Assert.Equal("s1", consumer.Text);
        Assert.Equal(7, consumer.Number);
        Assert.NotNull(consumer.Value);
        Assert.NotSame(obj, consumer.Value);
    }

    [Fact]
    public void ContainerScopeDefaultServiceRegistrationUsingPreservation()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        var container = builder.Build();
        Assert.Equal("s1", container.Resolve<string>());
    }

    [Fact]
    public void ContainerScopeMultipleServiceRegistrationsUsingPreservation()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        builder.RegisterInstance("s2").PreserveExistingDefaults();
        builder.RegisterInstance("s3").PreserveExistingDefaults();
        var container = builder.Build();
        Assert.Equal("s1", container.Resolve<string>());
    }

    [Fact]
    public void ContainerScopePreserveDoesNotOverrideDefault()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        builder.RegisterInstance("s2").PreserveExistingDefaults();
        var container = builder.Build();
        Assert.Equal("s1", container.Resolve<string>());
    }

    [Fact]
    public void ContainerScopePreserveSupportsIEnumerable()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        builder.RegisterInstance("s2").PreserveExistingDefaults();
        builder.RegisterInstance("s3").PreserveExistingDefaults();
        var container = builder.Build();
        var resolved = container.Resolve<IEnumerable<string>>().ToList();
        Assert.Equal(3, resolved.Count);
        Assert.True(resolved.Contains("s1"), "The first service wasn't present.");
        Assert.True(resolved.Contains("s2"), "The second service wasn't present.");
        Assert.True(resolved.Contains("s3"), "The third service wasn't present.");
    }

    [Fact]
    public void ContainerScopeSimpleRegistrationPreservationStillAllowsOverride()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        builder.RegisterInstance("s2").PreserveExistingDefaults();
        builder.RegisterInstance("s3");
        var container = builder.Build();
        Assert.Equal("s3", container.Resolve<string>());
    }

    [Fact]
    public void NestedScopeComplexConsumerServicesResolve()
    {
        // This is an all-around "integration test" with property injection,
        // constructor injection, different service types, some overrides, etc.
        // all in one - just to see it all working together.
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        builder.Register(c => 7);
        builder.Register(c => 8).PreserveExistingDefaults();
        var obj = new object();
        builder.RegisterInstance(obj);
        builder.Register(c => new object());

        var container = builder.Build();
        var scope = container.BeginLifetimeScope(
            b =>
            {
                b.RegisterInstance("s2").PreserveExistingDefaults();
                b.Register(c => 9);
                b.RegisterInstance(obj);
                builder.Register(c => new object()).PreserveExistingDefaults();
                b.RegisterType<ComplexConsumer>().PropertiesAutowired();
            });

        var consumer = scope.Resolve<ComplexConsumer>();
        Assert.Equal("s1", consumer.Text);
        Assert.Equal(9, consumer.Number);
        Assert.NotNull(consumer.Value);
        Assert.Same(obj, consumer.Value);
    }

    [Fact]
    public void NestedScopeDefaultRegistrationCanOverrideParent()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance("s2"));
        Assert.Equal("s2", scope.Resolve<string>());
    }

    [Fact]
    public void NestedScopePreserveDefaultsCanFallBackToNestedParent()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        var container = builder.Build();
        var scope1 = container.BeginLifetimeScope(b => b.RegisterInstance("s2").PreserveExistingDefaults());
        var scope2 = scope1.BeginLifetimeScope(b => b.RegisterInstance("s3"));
        var scope3 = scope2.BeginLifetimeScope(b => b.RegisterInstance("s4").PreserveExistingDefaults());
        Assert.Equal("s3", scope3.Resolve<string>());
    }

    [Fact]
    public void NestedScopePreserveDefaultsCanFallBackToParent()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance("s2").PreserveExistingDefaults());
        Assert.Equal("s1", scope.Resolve<string>());
    }

    [Fact]
    public void NestedScopePreserveDefaultsCanFallBackToParentThroughMultipleNesting()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        var container = builder.Build();
        var scope1 = container.BeginLifetimeScope(b => b.RegisterInstance("s2").PreserveExistingDefaults());
        var scope2 = scope1.BeginLifetimeScope(b => b.RegisterInstance("s3").PreserveExistingDefaults());
        var scope3 = scope2.BeginLifetimeScope(b => b.RegisterInstance("s4").PreserveExistingDefaults());
        Assert.Equal("s1", scope3.Resolve<string>());
    }

    [Fact]
    public void NestedScopePreserveDefaultsCanFallbackToDefaultNestedRegistrations()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1");
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(
            b =>
            {
                b.RegisterInstance("s2");
                b.RegisterInstance("s3").PreserveExistingDefaults();
            });
        Assert.Equal("s2", scope.Resolve<string>());
    }

    [Fact]
    public void NestedScopePreserveStillSupportsIEnumerable()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("s1").PreserveExistingDefaults();
        builder.RegisterInstance("s2").PreserveExistingDefaults();
        builder.RegisterInstance("s3").PreserveExistingDefaults();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance("s4").PreserveExistingDefaults());
        var resolved = scope.Resolve<IEnumerable<string>>().ToList();
        Assert.Equal(4, resolved.Count);
        Assert.True(resolved.Contains("s1"), "The first service wasn't present.");
        Assert.True(resolved.Contains("s2"), "The second service wasn't present.");
        Assert.True(resolved.Contains("s3"), "The third service wasn't present.");
        Assert.True(resolved.Contains("s4"), "The fourth service wasn't present.");
    }

    private class ComplexConsumer
    {
        public int Number
        {
            get; private set;
        }

        public string Text
        {
            get; private set;
        }

        public object? Value
        {
            get; set;
        }

        public ComplexConsumer(int number, string text)
        {
            Number = number;
            Text = text;
        }
    }

    [Fact]
    public void LastInWins()
    {
        var cb = new ContainerBuilder();
        var inst1 = new object();
        var inst2 = new object();
        cb.RegisterInstance(inst1);
        cb.RegisterInstance(inst2);
        var c = cb.Build();
        Assert.Same(inst2, c.Resolve<object>());
    }
}
