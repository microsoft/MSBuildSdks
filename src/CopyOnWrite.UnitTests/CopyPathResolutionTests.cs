// Copyright (c) Microsoft Corporation. All rights reserved.
//
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Tasks;
using Microsoft.Build.UnitTests.Common;
using Microsoft.Build.Utilities;
using Microsoft.Build.Utilities.ProjectCreation;
using Shouldly;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Xunit;

namespace Microsoft.Build.CopyOnWrite.UnitTests;

public class CopyPathResolutionTests : MSBuildSdkTestBase
{
    // A single file uses the single-threaded copy path; multiple files use the parallel path.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    public void RelativePathsResolveAgainstItemFullPath(bool useDestinationFolder, int fileCount)
    {
        string projectDirectory = TestRootPath;
        Environment.CurrentDirectory.ShouldNotBe(projectDirectory);
        Directory.CreateDirectory(Path.Combine(projectDirectory, "src"));

        string[] fileNames = Enumerable.Range(1, fileCount).Select(i => $"file{i}.txt").ToArray();
        foreach (string fileName in fileNames)
        {
            File.WriteAllText(Path.Combine(projectDirectory, "src", fileName), fileName);
        }

        BuildEngine engine = BuildEngine.Create();
        Copy copy = new Copy
        {
            BuildEngine = engine,
            RetryDelayMilliseconds = 1,
            SourceFiles = fileNames.Select(f => (ITaskItem)new ProjectTaskItem(Path.Combine("src", f), projectDirectory)).ToArray(),
        };

        if (useDestinationFolder)
        {
            copy.DestinationFolder = new ProjectTaskItem("dest", projectDirectory);
        }
        else
        {
            copy.DestinationFiles = fileNames.Select(f => (ITaskItem)new ProjectTaskItem(Path.Combine("dest", f), projectDirectory)).ToArray();
        }

        copy.Execute().ShouldBeTrue();
        engine.ErrorEvents.ShouldBeEmpty();

        foreach (string fileName in fileNames)
        {
            File.ReadAllText(Path.Combine(projectDirectory, "dest", fileName)).ShouldBe(fileName);
        }

        copy.CopiedFiles.Select(i => i.ItemSpec).ShouldBe(fileNames.Select(f => Path.Combine("dest", f)), ignoreOrder: true);
    }

    /// <summary>
    /// Mimics an engine item, whose FullPath metadata is relative to the project directory rather than the process current directory.
    /// </summary>
    private sealed class ProjectTaskItem : ITaskItem
    {
        private readonly TaskItem _inner;
        private readonly string _fullPath;

        public ProjectTaskItem(string itemSpec, string projectDirectory)
        {
            _inner = new TaskItem(itemSpec);
            _fullPath = Path.Combine(projectDirectory, itemSpec);
        }

        public string ItemSpec
        {
            get => _inner.ItemSpec;
            set => _inner.ItemSpec = value;
        }

        public ICollection MetadataNames => _inner.MetadataNames;

        public int MetadataCount => _inner.MetadataCount;

        public string GetMetadata(string metadataName) =>
            string.Equals(metadataName, "FullPath", StringComparison.OrdinalIgnoreCase) ? _fullPath : _inner.GetMetadata(metadataName);

        public void SetMetadata(string metadataName, string metadataValue) => _inner.SetMetadata(metadataName, metadataValue);

        public void RemoveMetadata(string metadataName) => _inner.RemoveMetadata(metadataName);

        public void CopyMetadataTo(ITaskItem destinationItem) => _inner.CopyMetadataTo(destinationItem);

        public IDictionary CloneCustomMetadata() => _inner.CloneCustomMetadata();
    }
}
