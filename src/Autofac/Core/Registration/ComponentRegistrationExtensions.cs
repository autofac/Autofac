// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Internal Extension methods for component registrations.
/// </summary>
internal static class ComponentRegistrationExtensions
{
    /// <summary>
    /// Gets a value indicating whether a given registration is adapting another registration.
    /// </summary>
    /// <param name="componentRegistration">The component registration.</param>
    /// <returns>True if adapting; false otherwise.</returns>
    public static bool IsAdapting(this IComponentRegistration componentRegistration)
    {
        return componentRegistration.Target != componentRegistration;
    }

    /// <summary>
    /// Gets the registration that builds and holds the pipeline for a registration a registry adds.
    /// </summary>
    /// <param name="componentRegistration">The component registration.</param>
    /// <returns>The owner, or <see langword="null"/> for a registration type that holds its own.</returns>
    public static ComponentRegistration? PipelineOwner(this IComponentRegistration componentRegistration) => componentRegistration switch
    {
        ComponentRegistration owner => owner,
        ComponentRegistrationLifetimeDecorator { Inner: ComponentRegistration owner } => owner,
        _ => null,
    };

    /// <summary>
    /// Waits while another thread raises the registered event for a registration and builds its
    /// pipeline, so what its handlers add, such as metadata, is visible (issue #1500).
    /// </summary>
    /// <param name="componentRegistration">The component registration.</param>
    public static void WaitUntilRegistered(this IComponentRegistration componentRegistration)
        => componentRegistration.PipelineOwner()?.WaitUntilRegistered();
}
