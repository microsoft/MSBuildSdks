// Copyright (c) Microsoft Corporation. All rights reserved.
//
// Licensed under the MIT license.

using Microsoft.Build.Execution;
using Microsoft.Build.Framework;
using Microsoft.Build.UnitTests.Common;
using Microsoft.Build.Utilities.ProjectCreation;
using Shouldly;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Microsoft.Build.Traversal.UnitTests
{
    public class SolutionTests : MSBuildSdkTestBase
    {
        [Fact]
        public void SolutionProjectReferenceGlobalPropertiesToRemoveIsRespected()
        {
            ProjectCreator child = ProjectCreator.Create(path: GetTempFile("child.proj"))
                .Target("ShouldSkipProject")
                    .TaskMessage("ShouldSkipProject: $(RemoveMe) / $(RemoveEverywhere) / $(KeepMe)", MessageImportance.High)
                .Save();

            ProjectCreator solution = ProjectCreator.Templates.SolutionMetaproj(TestRootPath, child)
                .ItemUpdate("ProjectReference", child.FullPath, metadata: new Dictionary<string, string>
                {
                    ["GlobalPropertiesToRemove"] = "RemoveMe",
                })
                .Save();

            ProjectCreator.Create(path: GetTempFile("parent.proj"))
                .Target("Build")
                    .Task("MSBuild", parameters: new Dictionary<string, string>
                    {
                        ["Projects"] = solution.FullPath,
                        ["Targets"] = "GetProjectsToSkip",
                        ["Properties"] = "RemoveMe=remove;RemoveEverywhere=shared;KeepMe=keep;_GlobalPropertiesToRemoveFromProjectReferences=RemoveEverywhere",
                    })
                .Save()
                .TryBuild("Build", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
            buildOutput.Messages.High.ShouldContain("ShouldSkipProject:  /  / keep", buildOutput.GetConsoleLog());
        }

        [Fact]
        public void SolutionsCanSkipProjects()
        {
            ProjectCreator projectA = ProjectCreator.Templates
                .ProjectWithBuildOutput("Build")
                .Target("ShouldSkipProject", returns: "@(ProjectToSkip)")
                    .ItemInclude("ProjectToSkip", "$(MSBuildProjectFullPath)", condition: "false", metadata: new Dictionary<string, string> { ["Message"] = "Project A is not skipped!" })
                .Save(Path.Combine(TestRootPath, "ProjectA", "ProjectA.csproj"));

            ProjectCreator projectB = ProjectCreator.Templates
                .ProjectWithBuildOutput("Build")
                .Target("ShouldSkipProject", returns: "@(ProjectToSkip)")
                    .ItemInclude("ProjectToSkip", "$(MSBuildProjectFullPath)", condition: "true", metadata: new Dictionary<string, string> { ["Message"] = "Project B is skipped!" })
                .Save(Path.Combine(TestRootPath, "ProjectB", "ProjectB.csproj"));

            ProjectCreator.Templates.SolutionMetaproj(
                TestRootPath,
                new[] { projectA, projectB })
                .Property("TraversalSkipUnsupportedProjects", bool.TrueString)
                .TryBuild("Build", out bool result, out BuildOutput buildOutput, out IDictionary<string, TargetResult> targetOutputs);

            result.ShouldBeTrue();

            buildOutput.Messages.High.ShouldContain(i => i.Contains("Project B is skipped!"));

            targetOutputs.TryGetValue("Build", out TargetResult buildTargetResult).ShouldBeTrue();

            buildTargetResult.Items.ShouldHaveSingleItem()
                .ItemSpec.ShouldBe(Path.Combine("bin", "ProjectA.dll"));
        }

        [Fact]
        public void IsUsingMicrosoftTraversalSdkSet()
        {
            ProjectCreator.Templates
                .SolutionMetaproj(TestRootPath)
                .TryGetPropertyValue("UsingMicrosoftTraversalSdk", out string usingMicrosoftTraversalSdk);

            usingMicrosoftTraversalSdk.ShouldBe("true", StringCompareShould.IgnoreCase);
        }
    }
}