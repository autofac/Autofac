// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Features.AttributeFilters;

namespace Autofac.Specification.Test.Features.AttributeFilters;

public class MetadataFilterTestsFromAttributeFilterTests
{
    private interface ILogger
    {
    }

    private class ConsoleLogger : ILogger
    {
    }

    private class FileLogger : ILogger
    {
    }

    private interface IAdapter
    {
    }

    private class MsBuildAdapter : IAdapter
    {
    }

    private class DteAdapter : IAdapter
    {
    }

    private class ToolWindowAdapter : IAdapter
    {
    }

    private class SolutionExplorerMetadata
    {
        public SolutionExplorerMetadata(
        [MetadataFilter("Target", "Solution")] IEnumerable<IAdapter> adapters,
        [MetadataFilter("LoggerName", "Solution")] ILogger logger)
        {
            Adapters = adapters.ToList();
            Logger = logger;
        }

        public List<IAdapter> Adapters
        {
            get; set;
        }

        public ILogger Logger
        {
            get; set;
        }
    }

    private class AdapterMetadata
    {
        public string? Target
        {
            get; set;
        }
    }

    [Fact]
    public void ComponentsThatAreNotUsedDoNotGetActivated()
    {
        var adapterActivationCount = 0;
        var builder = new ContainerBuilder();
        builder.RegisterType<MsBuildAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Solution"))
            .As<IAdapter>()
            .OnActivating(h => adapterActivationCount++);

        builder.RegisterType<DteAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Solution"))
            .As<IAdapter>()
            .OnActivating(h => adapterActivationCount++);

        builder.RegisterType<ToolWindowAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Other"))
            .As<IAdapter>()
            .OnActivating(h => adapterActivationCount++);

        builder.RegisterType<ConsoleLogger>()
            .WithMetadata("LoggerName", "Solution")
            .As<ILogger>();

        builder.RegisterType<SolutionExplorerMetadata>()
            .WithAttributeFiltering();

        var container = builder.Build();

        container.Resolve<SolutionExplorerMetadata>();

        Assert.Equal(2, adapterActivationCount);
    }

    [Fact]
    public void MetadataFilterIsAppliedOnConstructorDependencyMultiple()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<MsBuildAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Solution"))
            .As<IAdapter>();

        builder.RegisterType<DteAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Solution"))
            .As<IAdapter>();

        builder.RegisterType<ToolWindowAdapter>()
            .WithMetadata<AdapterMetadata>(m => m.For(am => am.Target, "Other"))
            .As<IAdapter>();

        builder.RegisterType<ConsoleLogger>()
            .WithMetadata("LoggerName", "Solution")
            .As<ILogger>();

        builder.RegisterType<SolutionExplorerMetadata>().WithAttributeFiltering();

        var container = builder.Build();

        var allAdapters = container.Resolve<IEnumerable<IAdapter>>().Count();

        Assert.Equal(3, allAdapters);

        var explorer = container.Resolve<SolutionExplorerMetadata>();

        Assert.Equal(2, explorer.Adapters.Count);
    }

    [Fact]
    public void MetadataFilterIsAppliedOnConstructorDependencySingle()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<ConsoleLogger>()
            .WithMetadata("LoggerName", "Solution")
            .As<ILogger>();

        builder.RegisterType<FileLogger>()
            .WithMetadata("LoggerName", "Other")
            .As<ILogger>();

        builder.RegisterType<SolutionExplorerMetadata>()
            .WithAttributeFiltering();

        var container = builder.Build();

        var explorer = container.Resolve<SolutionExplorerMetadata>();

        Assert.IsType<ConsoleLogger>(explorer.Logger);
    }
}
