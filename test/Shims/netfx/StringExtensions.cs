// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETFRAMEWORK

namespace System;

/// <summary>
/// Supplies <c>string.StartsWith(char)</c>, which .NET Framework lacks.
/// </summary>
internal static class StringExtensions
{
    /// <summary>
    /// Determines whether the string starts with <paramref name="value"/>.
    /// </summary>
    /// <param name="text">The string to check.</param>
    /// <param name="value">The character to look for.</param>
    /// <returns><see langword="true"/> if the first character is <paramref name="value"/>.</returns>
    public static bool StartsWith(this string text, char value)
        => text.Length > 0 && text[0] == value;
}

#endif
