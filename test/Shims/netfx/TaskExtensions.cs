// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETFRAMEWORK

namespace System.Threading.Tasks;

/// <summary>
/// Supplies <c>Task.IsCompletedSuccessfully</c> and <c>Task.WaitAsync</c>, which .NET Framework lacks.
/// </summary>
internal static class TaskExtensions
{
    extension(Task task)
    {
        /// <summary>
        /// Gets a value indicating whether the task ran to completion.
        /// </summary>
        public bool IsCompletedSuccessfully => task.Status == TaskStatus.RanToCompletion;

        /// <summary>
        /// Waits for the task to complete, failing if it takes longer than <paramref name="timeout"/>.
        /// </summary>
        /// <param name="timeout">How long to wait.</param>
        /// <returns>A task that completes when <paramref name="task"/> does.</returns>
        /// <exception cref="TimeoutException">Thrown if the timeout elapses first.</exception>
        public async Task WaitAsync(TimeSpan timeout)
        {
            if (await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false) != task)
            {
                throw new TimeoutException();
            }

            await task.ConfigureAwait(false);
        }
    }
}

#endif
