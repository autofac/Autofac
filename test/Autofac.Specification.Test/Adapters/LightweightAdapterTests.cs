// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Runtime.CompilerServices;
using Autofac.Core;
using Autofac.Features.Indexed;
using Autofac.Features.Metadata;
using Autofac.Specification.Test.Scenarios.Adapters;

namespace Autofac.Specification.Test.Adapters;

[SuppressMessage("CA1052", "CA1052", Justification = "Test containers may not be static.")]
public class LightweightAdapterTests
{
    private interface IFirstAdapted
    {
    }

    private interface ISecondAdapted
    {
    }

    [Fact]
    public void AdapterExposingSeveralServicesIsSharedByThem()
    {
        // Issue #1500: each service is queried separately, and must get the same adapter.
        var builder = new ContainerBuilder();
        builder.RegisterType<Command>();
        builder.RegisterAdapter<Command, BothAdapted>(cmd => new BothAdapted())
            .As<IFirstAdapted>()
            .As<ISecondAdapted>()
            .SingleInstance();
        using var container = builder.Build();

        var second = container.Resolve<ISecondAdapted>();

        Assert.Same(second, container.Resolve<IFirstAdapted>());
        Assert.Single(container.Resolve<IEnumerable<IFirstAdapted>>());
    }

    [Fact]
    public void AdapterSharedInAChildScopeIsReleasedWithTheScope()
    {
        // Issue #1500: the container's adapter source keeps the adapter it made for each adaptee so
        // every service gets the same one, and must not keep a disposed scope's adaptees alive.
        var builder = new ContainerBuilder();
        builder.RegisterAdapter<Command, BothAdapted>(cmd => new BothAdapted())
            .As<IFirstAdapted>()
            .As<ISecondAdapted>();
        using var container = builder.Build();

        var adaptee = ResolveInChildScope(container);

        WaitForCollection(adaptee);
    }

    [SuppressMessage("CA1034", "CA1034", Justification = "Type is used as a test scenario/context holder.")]
    public class AdaptingTypeToType
    {
        private readonly IEnumerable<Command> _commands = new[]
        {
            new Command(),
            new Command(),
        };

        private readonly IEnumerable<IToolbarButton> _toolbarButtons;

        public AdaptingTypeToType()
        {
            var builder = new ContainerBuilder();
            foreach (var command in _commands)
            {
                builder.RegisterInstance(command);
            }

            builder.RegisterAdapter<Command, ToolbarButton>(cmd => new ToolbarButton(cmd))
                .As<IToolbarButton>();
            var container = builder.Build();
            _toolbarButtons = container.Resolve<IEnumerable<IToolbarButton>>();
        }

        [Fact]
        public void AdaptingTypeSeesKeysOfAdapteeType()
        {
            var builder = new ContainerBuilder();

            builder.RegisterType<Command>().Keyed<Command>("Command");
            builder.RegisterType<AnotherCommand>().Keyed<AnotherCommand>("AnotherCommand");
            builder.RegisterAdapter<Command, AnotherCommand>(c => new AnotherCommand());

            var container = builder.Build();

            var command = container.Resolve<IIndex<string, AnotherCommand>>()["Command"];
            Assert.NotNull(command);
            Assert.IsType<AnotherCommand>(command);

            var anotherCommand = container.Resolve<IIndex<string, AnotherCommand>>()["AnotherCommand"];
            Assert.NotNull(anotherCommand);
            Assert.IsType<AnotherCommand>(anotherCommand);
        }

        [Fact]
        public void EachInstanceOfTheTargetTypeIsAdapted()
        {
            Assert.True(_commands.All(cmd => _toolbarButtons.Any(b => b.Command == cmd)));
        }
    }

    [SuppressMessage("CA1034", "CA1034", Justification = "Type is used as a test scenario/context holder.")]
    public class OnTopOfAnotherAdapter
    {
        private const string NameKey = "Name";
        private const string Name = "N";
        private readonly Command _from = new();
        private readonly ToolbarButton _to;

        public OnTopOfAnotherAdapter()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(_from).WithMetadata(NameKey, Name);
            builder.RegisterAdapter<Meta<Command>, ToolbarButton>(
                cmd => new ToolbarButton(cmd.Value, (string)cmd.Metadata[NameKey]!));
            var container = builder.Build();
            _to = container.Resolve<ToolbarButton>();
        }

        [Fact]
        public void AdaptedMetadataIsPassed()
        {
            Assert.Equal(Name, _to.Name);
        }
    }

    private interface IService
    {
    }

    private class Implementer1 : IService
    {
    }

    private class Implementer2 : IService
    {
    }

    private class Decorator : IService
    {
        public Decorator(IService decorated)
        {
            Decorated = decorated;
        }

        public IService Decorated
        {
            get;
        }
    }

    [SuppressMessage("CA1034", "CA1034", Justification = "Type is used as a test scenario/context holder.")]
    public class DecoratorParameterization
    {
        private readonly IContainer _container;

        public DecoratorParameterization()
        {
            var builder = new ContainerBuilder();
            builder.Register((ctx, p) => new ParameterizedImplementer(p)).Named<IParameterizedService>("from");
            builder.RegisterDecorator<IParameterizedService>((ctx, p, s) => new ParameterizedDecorator1(s, p), "from", "to");
            builder.RegisterDecorator<IParameterizedService>((ctx, p, s) => new ParameterizedDecorator2(s, p), "to");
            _container = builder.Build();
        }

        [Fact]
        public void ParametersGoToTheDecoratedInstance()
        {
            var resolved = _container.Resolve<IParameterizedService>(TypedParameter.From<IService>(new Implementer1()));
            var dec2 = Assert.IsType<ParameterizedDecorator2>(resolved);
            Assert.Empty(dec2.Parameters.OfType<TypedParameter>());
            var dec1 = Assert.IsType<ParameterizedDecorator1>(dec2.Implementer);
            Assert.Empty(dec1.Parameters.OfType<TypedParameter>());
            var imp = Assert.IsType<ParameterizedImplementer>(dec1.Implementer);
            Assert.Single(imp.Parameters.OfType<TypedParameter>());
        }

        public interface IParameterizedService
        {
            IEnumerable<Parameter> Parameters
            {
                get;
            }
        }

        public class ParameterizedImplementer : IParameterizedService
        {
            public ParameterizedImplementer(IEnumerable<Parameter> parameters)
            {
                Parameters = parameters;
            }

            public IEnumerable<Parameter> Parameters
            {
                get;
            }
        }

        public class ParameterizedDecorator1 : IParameterizedService
        {
            public ParameterizedDecorator1(IParameterizedService implementer, IEnumerable<Parameter> parameters)
            {
                Implementer = implementer;
                Parameters = parameters;
            }

            public IParameterizedService Implementer
            {
                get;
            }

            public IEnumerable<Parameter> Parameters
            {
                get;
            }
        }

        public class ParameterizedDecorator2 : IParameterizedService
        {
            public ParameterizedDecorator2(IParameterizedService implementer, IEnumerable<Parameter> parameters)
            {
                Implementer = implementer;
                Parameters = parameters;
            }

            public IParameterizedService Implementer
            {
                get;
            }

            public IEnumerable<Parameter> Parameters
            {
                get;
            }
        }
    }

    [SuppressMessage("CA1034", "CA1034", Justification = "Type is used as a test scenario/context holder.")]
    public class DecoratingANamedService
    {
        private readonly IContainer _container;

        public DecoratingANamedService()
        {
            const string From = "from";
            var builder = new ContainerBuilder();
            builder.RegisterType<Implementer1>().Named<IService>(From);
            builder.RegisterType<Implementer2>().Named<IService>(From);
            builder.RegisterDecorator<IService>(s => new Decorator(s), From);
            _container = builder.Build();
        }

        [Fact]
        public void TheDefaultNamedInstanceIsTheDefaultDecoratedInstance()
        {
            var d = _container.Resolve<IService>();
            Assert.IsType<Implementer2>(((Decorator)d).Decorated);
        }

        [Fact]
        public void AllInstancesAreDecorated()
        {
            var all = _container.Resolve<IEnumerable<IService>>()
                .Cast<Decorator>()
                .Select(d => d.Decorated);

            Assert.Equal(2, all.Count());
            Assert.Contains(all, i => i is Implementer1);
            Assert.Contains(all, i => i is Implementer2);
        }
    }

    private class BothAdapted : IFirstAdapted, ISecondAdapted
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveInChildScope(IContainer container)
    {
        using var scope = container.BeginLifetimeScope(b => b.RegisterType<Command>());
        scope.Resolve<IFirstAdapted>();
        scope.Resolve<ISecondAdapted>();
        return new WeakReference(scope.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Command))).Single());
    }

    private static void WaitForCollection(WeakReference reference)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (reference.IsAlive && DateTime.UtcNow < deadline)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(reference.IsAlive);
    }
}
