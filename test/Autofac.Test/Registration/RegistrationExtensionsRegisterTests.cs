// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;

namespace Autofac.Test.Registration;

#nullable enable

public class RegistrationExtensionsRegisterTests
{
    private class MyDep1
    {
    }

    private class MyDep2
    {
    }

    private class MyDep3
    {
    }

    private class MyDep4
    {
    }

    private class MyDep5
    {
    }

    private class MyDep6
    {
    }

    private class MyDep7
    {
    }

    private class MyDep8
    {
    }

    private class MyDep9
    {
    }

    private class MyDep10
    {
    }

    private class MyComponent
    {
        public MyComponent(MyDep1 d1)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8, MyDep9 d9)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8, MyDep9 d9, MyDep10 d10)
        {
        }
    }

    private static readonly Type[] _allDeps = new[]
    {
        typeof(MyDep1),
        typeof(MyDep2),
        typeof(MyDep3),
        typeof(MyDep4),
        typeof(MyDep5),
        typeof(MyDep6),
        typeof(MyDep7),
        typeof(MyDep8),
        typeof(MyDep9),
        typeof(MyDep10),
    };

    private ContainerBuilder GetBuilderWithDeps()
    {
        var builder = new ContainerBuilder();

        builder.RegisterTypes(_allDeps);

        return builder;
    }

    private void AssertThrowsViaInvocation<TException>(Action testCode)
        where TException : Exception
    {
        Assert.Throws<TException>(() =>
        {
            try
            {
                testCode();
            }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException is not null)
                {
                    throw ex.InnerException;
                }

                throw;
            }
        });
    }

    /// <summary>
    /// Generate a concrete register overload from the given set of types, indicating whether you want the one with a component context
    /// at the start, or not.
    /// </summary>
    private MethodInfo GetRegisterMethod(Type[] types, bool withComponentContext)
    {
        static bool MethodDelegateFuncHasIComponentContext(MethodInfo method)
        {
            var parameters = method.GetParameters();
            var genericArgs = parameters[parameters.Length - 1].ParameterType.GetGenericArguments();
            return genericArgs.Length > 0 && genericArgs[0] == typeof(IComponentContext);
        }

        var genericMethod = typeof(RegistrationExtensions).GetMethods(BindingFlags.Static | BindingFlags.Public)
                                                          .FirstOrDefault(x => x.Name == nameof(RegistrationExtensions.Register) &&
                                                                      x.GetGenericArguments().Length == types.Length + 1 &&
                                                                      MethodDelegateFuncHasIComponentContext(x) == withComponentContext);

        var actualMethod = genericMethod!.MakeGenericMethod(types.Append(typeof(MyComponent)).ToArray());

        return actualMethod;
    }

    public static IEnumerable<object[]> GetGenericOverloadTypeSets()
    {
        // Return a set of type arrays, each one with an additional type in the set.
        for (var idx = 0; idx < _allDeps.Length; idx++)
        {
            yield return new[] { _allDeps.Take(idx + 1).ToArray() };
        }
    }

    [Theory]
    [MemberData(nameof(GetGenericOverloadTypeSets))]
    public void Register_GenericOverloadsNullDelegate(Type[] types)
    {
        var builder = GetBuilderWithDeps();

        var registerMethod = GetRegisterMethod(types, withComponentContext: false);

        // Invoke generated delegate.
        AssertThrowsViaInvocation<ArgumentNullException>(() => registerMethod.Invoke(null, new[] { builder, null }));
    }

    [Theory]
    [MemberData(nameof(GetGenericOverloadTypeSets))]
    public void Register_GenericOverloadsWithContextNullDelegate(Type[] types)
    {
        var builder = GetBuilderWithDeps();

        var registerMethod = GetRegisterMethod(types, withComponentContext: true);

        // Invoke generated delegate.
        AssertThrowsViaInvocation<ArgumentNullException>(() => registerMethod.Invoke(null, new[] { builder, null }));
    }

    private interface IA
    {
    }

    [Fact]
    public void Register_UnsupportedService()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => "hello").As<IA>();
        Assert.Throws<ArgumentException>(() => builder.Build());
    }
}
