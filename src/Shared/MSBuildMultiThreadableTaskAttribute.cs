// Copyright (c) Microsoft Corporation. All rights reserved.
//
// Licensed under the MIT license.

using System;

namespace Microsoft.Build.Framework
{
    /// <summary>
    /// Marks a task as safe to run in-process in MSBuild's multithreaded mode (-mt).
    /// </summary>
    /// <remarks>
    /// MSBuild matches this attribute by namespace and name only, so this polyfill opts tasks in without referencing
    /// an MSBuild version that defines it. Older MSBuild versions ignore it.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    internal sealed class MSBuildMultiThreadableTaskAttribute : Attribute
    {
    }
}
