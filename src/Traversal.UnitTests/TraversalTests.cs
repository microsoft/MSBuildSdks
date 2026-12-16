// Copyright (c) Microsoft Corporation. All rights reserved.
//
// Licensed under the MIT license.

using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;
using Microsoft.Build.Framework;
using Microsoft.Build.Graph;
using Microsoft.Build.Logging;
using Microsoft.Build.UnitTests.Common;
using Microsoft.Build.Utilities.ProjectCreation;
using Shouldly;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Microsoft.Build.Traversal.UnitTests
{
    public class TraversalTests : MSBuildSdkTestBase
    {
        [Theory]
        [InlineData("Rebuild")]
        [InlineData("Build")]
        [InlineData("GetTargetPath")]
        public void CollectsProjectReferenceBuildTargetOutputs(string target)
        {
            ProjectCreator traversalProject = ProjectCreator.Templates.TraversalProject(
                    projectReferences: new string[]
                    {
                        ProjectCreator.Templates.ProjectWithBuildOutput(target)
                            .Save(GetTempFile(Path.Combine("A", "A.csproj"))),
                        ProjectCreator.Templates.ProjectWithBuildOutput(target)
                            .Save(GetTempFile(Path.Combine("B", "B.csproj"))),
                    })
                .Property("SkipResolvePackageAssets", bool.TrueString)
                .Target("ResolvePackageAssets")
                .Save(GetTempFile("dirs.proj"))
                .TryBuild(target, out bool result, out BuildOutput buildOutput, out IDictionary<string, TargetResult> targetOutputs);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());

            targetOutputs.ShouldContainKey(target, buildOutput.GetConsoleLog());

            targetOutputs[target].Items.Select(i => i.ItemSpec).ShouldBe(
                new[]
                {
                    Path.Combine("bin", "A.dll"),
                    Path.Combine("bin", "B.dll"),
                },
                buildOutput.GetConsoleLog());
        }

        [Fact]
        public void ImplicitFrameworkReferencesDisabledByDefault()
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    new string[0],
                    path: GetTempFile("dirs.proj"))
                .Save()
                .TryGetPropertyValue("DisableImplicitFrameworkReferences", out string disableImplicitFrameworkReferences);

            disableImplicitFrameworkReferences.ShouldBe(bool.TrueString, StringCompareShould.IgnoreCase);
        }

        [Theory]
        [InlineData("dirs.proj")]
        [InlineData("Dirs.proj")]
        [InlineData("Dirs.Proj")]
        [InlineData("DiRs.PrOj")]
        public void IsTraversalPropertyCaseInsensitive(string projectName)
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    new string[0],
                    path: GetTempFile(projectName))
                .Save()
                .TryGetPropertyValue("IsTraversal", out string isTraversal);

            isTraversal.ShouldBe("true", StringCompareShould.IgnoreCase);
        }

        [Theory]
        [InlineData("dirs.proj", "true")]
        [InlineData("asdf.proj", "")]
        public void IsTraversalPropertySetCorrectly(string projectName, string expectedValue)
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    new string[0],
                    path: GetTempFile(projectName))
                .Save()
                .TryGetPropertyValue("IsTraversal", out string isTraversal);

            isTraversal.ShouldBe(expectedValue, StringCompareShould.IgnoreCase);
        }

        [Fact]
        public void IsUsingMicrosoftTraversalSdkSet()
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    new string[0],
                    path: GetTempFile("dirs.proj"))
                .Save()
                .TryGetPropertyValue("UsingMicrosoftTraversalSdk", out string usingMicrosoftTraversalSdk);

            usingMicrosoftTraversalSdk.ShouldBe("true", StringCompareShould.IgnoreCase);
        }

        [Theory]
        [InlineData(null, "F15898EAC7F347EA9011A752F0F4B81C")]
        [InlineData("Build", "F15898EAC7F347EA9011A752F0F4B81C")]
        [InlineData("Target1", "7D37800C941546489A320E1B2C0480BC")]
        public void ProjectReferenceCanSpecifyTargets(string targets, string expected)
        {
            ProjectCreator projectA = ProjectCreator.Create(
                    path: GetTempFile("ProjectA.csproj"))
                .Target("Build")
                    .TaskMessage("F15898EAC7F347EA9011A752F0F4B81C", MessageImportance.High)
                .Target("Target1")
                    .TaskMessage("7D37800C941546489A320E1B2C0480BC", MessageImportance.High)
                .Save();

            ProjectCreator
                .Templates
                .TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    customAction: creator => creator.ItemProjectReference(projectA, metadata: new Dictionary<string, string>
                    {
                        ["Targets"] = targets,
                    }))
                .Save()
                .TryBuild(out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue();

            buildOutput.Messages.High.ShouldBe(
                new[]
                {
                    expected,
                });
        }

        [Theory]
        [InlineData("Build")]
        [InlineData("Clean")]
        [InlineData("Pack")]
        [InlineData("Publish")]
        [InlineData("PublishContainer")]
        [InlineData("Test")]
        [InlineData("VSTest")]
        public void PropertiesAreSet(string target)
        {
            string[] projects = new[]
            {
                ProjectCreator.Templates.LogsMessage("$(Property1) / $(Property2)", MessageImportance.High, targetName: target, path: GetTempFileWithExtension(".proj"))
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCollection projectCollection = new ProjectCollection(new Dictionary<string, string>
            {
                ["Property1"] = "6A120037EE0E4D36865F3301CC2ABBB8",
                ["Property2"] = "8531F12EB990413BA95CD48A953F927E",
            });

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    projectCollection: projectCollection,
                    path: GetTempFile("dirs.proj"))
                .Save()
                .TryBuild(target, out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());

            buildOutput.Messages.High.ShouldBe(
                new[]
                {
                    "6A120037EE0E4D36865F3301CC2ABBB8 / 8531F12EB990413BA95CD48A953F927E",
                },
                buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("Build", "Build")]
        [InlineData("Clean", "Clean")]
        [InlineData("Pack", "Pack")]
        [InlineData("Publish", "Publish")]
        [InlineData("PublishContainer", "PublishContainer")]
        [InlineData("Test", "Test")]
        [InlineData("VSTest", "VSTest")]
        [InlineData("GetTargetPath", "GetTargetPath")]
        [InlineData("GetProjectsToSkip", "ShouldSkipProject")]
        public void ProjectReferenceGlobalPropertiesToRemoveIsRespected(string target, string childTarget)
        {
            ProjectCreator child = ProjectCreator.Create(path: GetTempFile("child.proj"))
                .Target("Build")
                .Target(childTarget)
                    .TaskMessage($"{childTarget}: $(RemoveMe) / $(AlsoRemoveMe) / $(RemoveEverywhere) / $(KeepMe) / $(Extra)", MessageImportance.High)
                .Save();

            ProjectCreator.Templates.TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    projectCollection: new ProjectCollection(new Dictionary<string, string>
                    {
                        ["RemoveMe"] = "one",
                        ["AlsoRemoveMe"] = "two",
                        ["RemoveEverywhere"] = "shared",
                        ["KeepMe"] = "keep",
                        ["_GlobalPropertiesToRemoveFromProjectReferences"] = ";RemoveEverywhere",
                    }),
                    customAction: creator => creator
                        .Property("TraversalGlobalProperties", "Extra=extra")
                        .ItemProjectReference(child)
                        .ItemProjectReference(child, metadata: new Dictionary<string, string>
                        {
                            ["GlobalPropertiesToRemove"] = "RemoveMe;AlsoRemoveMe",
                        }))
                .Save()
                .TryBuild(target, out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
            buildOutput.Messages.High.Where(message => message.StartsWith($"{childTarget}: ")).ShouldBe(
                new[] { $"{childTarget}: one / two /  / keep / extra", $"{childTarget}:  /  /  / keep / extra" },
                ignoreOrder: true,
                customMessage: buildOutput.GetConsoleLog());
        }

        [Fact]
        public void PlatformNegotiationRespectsGlobalPropertiesToRemove()
        {
            ProjectCreator child = ProjectCreator.Create(path: GetTempFile("child.proj"))
                .Target("GetTargetFrameworks")
                    .TaskMessage("Negotiation: $(RemoveMe) / $(RemoveEverywhere) / $(KeepMe)", MessageImportance.High)
                .Target("Build")
                .Save();

            ProjectCreator.Templates.TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    projectCollection: new ProjectCollection(new Dictionary<string, string>
                    {
                        ["RemoveMe"] = "remove",
                        ["RemoveEverywhere"] = "shared",
                        ["KeepMe"] = "keep",
                        ["_GlobalPropertiesToRemoveFromProjectReferences"] = ";RemoveEverywhere",
                    }),
                    customAction: creator => creator
                        .Property("EnableDynamicPlatformResolution", bool.TrueString)
                        .ItemProjectReference(child, metadata: new Dictionary<string, string>
                        {
                            ["GlobalPropertiesToRemove"] = "RemoveMe",
                        }))
                .Save()
                .TryBuild("Build", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
            buildOutput.Messages.High.ShouldContain("Negotiation:  /  / keep", buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("AutomaticallyUseReferenceAssemblyPackages", "true", "true")]
        [InlineData("AutomaticallyUseReferenceAssemblyPackages", null, "false")]
        [InlineData("BuildInParallel", "false", "false")]
        [InlineData("BuildInParallel", null, "true")]
        [InlineData("ContinueOnError", "true", "true")]
        [InlineData("ContinueOnError", null, "false")]
        [InlineData("DisableImplicitFrameworkReferences", "false", "false")]
        [InlineData("DisableImplicitFrameworkReferences", null, "true")]
        [InlineData("EnableDefaultItems", null, "false")]
        [InlineData("IsTraversal", null, "true")]
        [InlineData("RestoreProjectStyle", null, "PackageReference")]
        [InlineData("StopOnFirstFailure", "false", "false")]
        [InlineData("StopOnFirstFailure", null, "true")]
        [InlineData("TargetFramework", "net6.0", "net6.0")]
        [InlineData("TargetFramework", null, "net45")]
        [InlineData("TraversalProjectNames", "custom.proj", "custom.proj")]
        [InlineData("TraversalProjectNames", null, "dirs.proj")]
        [InlineData("UsingMicrosoftTraversalSdk", null, "true")]
        public void PropertiesHaveExpectedValues(string propertyName, string value, string expectedValue)
        {
            ProjectCreator.Templates.TraversalProject(
                path: GetTempFile("dirs.proj"))
                .Property(propertyName, value)
                .Save()
                .TryGetPropertyValue(propertyName, out string actualValue);

            actualValue.ShouldBe(expectedValue, StringComparer.OrdinalIgnoreCase, customMessage: $"Property {propertyName} should have a value of \"{expectedValue}\" but its value was \"{actualValue}\"");
        }

        [Theory]
        [InlineData("Publish")]
        [InlineData("PublishContainer")]
        public void PublishRespectsNoBuild(string target)
        {
            string[] projects = new[]
            {
                ProjectCreator.Create(path: GetTempFileWithExtension(".proj"))
                    .Target("Build")
                    .TaskMessage("02CA9347E8BB4C5E856BC0903780CC9B", MessageImportance.High)
                    .Target(target)
                    .TaskMessage("20B044FEEC3E435D90CE721012C6577E", MessageImportance.High)
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    projectCollection: new ProjectCollection(new Dictionary<string, string>
                    {
                        ["NoBuild"] = "true",
                    }),
                    path: GetTempFile("dirs.proj"))
                .Save()
                .TryBuild(target, out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());

            buildOutput.Messages.ShouldContain("20B044FEEC3E435D90CE721012C6577E", buildOutput.GetConsoleLog());
            buildOutput.Messages.ShouldNotContain("02CA9347E8BB4C5E856BC0903780CC9B", buildOutput.GetConsoleLog());
        }

        [Fact]
        public void SkipsNonExistentTargets()
        {
            string[] projects = new[]
            {
                ProjectCreator.Templates.LogsMessage("1E70CCD4EE5741C1B0E7389E90328CD4", MessageImportance.High, targetName: "2DAB5AF89C2F47AAA618A507B2FFBA51", path: GetTempFileWithExtension(".proj"))
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    path: GetTempFile("dirs.proj"))
                .Property("SkipNonexistentTargets", "true")
                .Save()
                .TryBuild("Clean", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("Build")]
        [InlineData("Clean")]
        [InlineData("Rebuild")]
        [InlineData("Pack")]
        [InlineData("Publish")]
        [InlineData("PublishContainer")]
        [InlineData("Test")]
        [InlineData("VSTest")]
        public void StaticGraphProjectReferenceTargetsAreSetForEachTraversalTarget(string target)
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    null,
                    GetTempFile("dirs.proj"))
                .Save()
                .TryGetItems("ProjectReferenceTargets", out IReadOnlyCollection<ProjectItem> items);
            if (target.Equals("Build") || target.Equals("Clean"))
            {
                string expectedTargetsMetadatumValue = target.Equals("Build") ? ".default" : target;
                IEnumerable<ProjectItem> filteredItems = items.Where(item => item.EvaluatedInclude.Equals(target));
                filteredItems.Where(item => item.GetMetadataValue("OuterBuild").Equals("true")
                    && item.GetMetadataValue("Targets").Equals(expectedTargetsMetadatumValue)).ShouldNotBeEmpty();
                filteredItems.Where(item => item.GetMetadataValue("OuterBuild").Equals(string.Empty)
                    && item.GetMetadataValue("Targets").Equals(expectedTargetsMetadatumValue)).ShouldNotBeEmpty();
            }
            else
            {
                items.Where(item => item.GetMetadataValue("Targets").Equals(target)).ShouldNotBeEmpty();
            }
        }

        [Fact]
        public void TargetFrameworksDoesNotBreakRestore()
        {
            string[] projects = new[]
            {
                ProjectCreator.Templates.SdkCsproj(
                        path: Path.Combine(TestRootPath, "ProjectA", "ProjectA.csproj"),
                        targetFramework: "net46")
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    path: GetTempFile("dirs.proj"),
                    customAction: creator => creator.Property("TargetFrameworks", "net45;net46"))
                .Save()
                .TryBuild("Restore", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("Property1=Value1", null, "Property1=Value1")]
        [InlineData("Property1=Value1", "Property2=Value2", "Property1=Value1;Property2=Value2")]
        public void TraversalGlobalPropertiesPreserveAdditionalProperties(string additionalProperties, string traversalGlobalProperties, string expected)
        {
            ProjectCreator
                .Templates
                .TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    customAction: creator =>
                    {
                        creator
                            .Property("TraversalGlobalProperties", traversalGlobalProperties)
                            .ItemProjectReference("one.csproj", metadata: new Dictionary<string, string>
                            {
                                ["AdditionalProperties"] = additionalProperties,
                            });
                    })
                .TryGetItems("ProjectReference", out IReadOnlyCollection<ProjectItem> items);

            ProjectItem item = items.ShouldHaveSingleItem();

            item.GetMetadataValue("AdditionalProperties").ShouldBe(expected);
        }

        [Theory]
        [InlineData("Platform=x86", "x86", null, null, null, null)]
        [InlineData(null, null, "Configuration=Debug", "Debug", null, null)]
        [InlineData(null, null, null, null, "TargetFramework=net472", "net472")]
        [InlineData("Platform=x64", "x64", "Configuration=Debug", "Debug", null, null)]
        public void TraversalPreserveWellKnownProperties(string setPlatformMetadata, string expectedPlatform, string setConfigurationMetadata, string expectedConfiguration, string setTargetFrameworkMetadata, string expectedTargetFramework)
        {
            // Create a project that prints out its Platform, Configuration, and TargetFramework in the Build target.
            string csProj = GetSkeletonCSProjWithMessageTasksPrintingWellKnownMetadata("A").FullPath;

            // Create a traversal project that invokes the csproj.
            ProjectCreator subTraversalProject = ProjectCreator
                .Templates
                .TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    customAction: creator =>
                    {
                        var metadata = new Dictionary<string, string>();
                        if (setPlatformMetadata != null)
                        {
                            metadata["SetPlatform"] = setPlatformMetadata;
                        }

                        if (setConfigurationMetadata != null)
                        {
                            metadata["SetConfiguration"] = setConfigurationMetadata;
                        }

                        if (setTargetFrameworkMetadata != null)
                        {
                            metadata["SetTargetFramework"] = setTargetFrameworkMetadata;
                        }

                        creator.ItemProjectReference(csProj, metadata: metadata);
                    })
                .Save()
                .TryBuild("Build", out bool result, out BuildOutput buildOutput);

            ProjectCreator GetSkeletonCSProjWithMessageTasksPrintingWellKnownMetadata(string projectName)
            {
                return ProjectCreator.Templates.SdkCsproj(path: GetTempFile($"{projectName}.csproj"), sdk: string.Empty)
                    .Target("Build")
                    .TaskMessage("Platform: $(Platform)")
                    .TaskMessage("Configuration: $(Configuration)")
                    .TaskMessage("TargetFramework: $(TargetFramework)")
                    .Save();
            }

            // Verify we received three normal messages and that the csproj received the right properties from the traversal project.
            buildOutput.Messages.Normal.Count().ShouldBe(3);

            if (setPlatformMetadata != null)
            {
                buildOutput.Messages.Normal.ShouldContain($"Platform: {expectedPlatform}");
            }

            if (setConfigurationMetadata != null)
            {
                buildOutput.Messages.Normal.ShouldContain($"Configuration: {expectedConfiguration}");
            }

            if (setTargetFrameworkMetadata != null)
            {
                buildOutput.Messages.Normal.ShouldContain($"TargetFramework: {expectedTargetFramework}");
            }
        }

        [Theory]
        [InlineData("Build", true, false)]
        [InlineData("Build", true, true)]
        [InlineData("Build", false, false)]
        [InlineData("Build", false, true)]
        [InlineData("Clean", true, false)]
        [InlineData("Clean", true, true)]
        public void ProjectReferencePlatformMatchesStaticGraph(string target, bool enableDynamicPlatformResolution, bool isGraphBuild)
        {
            ProjectCreator CreateProject(string name, string platforms, string defaultPlatform)
            {
                return ProjectCreator.Create(path: GetTempFile(Path.Combine(name, $"{name}.proj")), defaultTargets: "Build")
                    .Property("GlobalPlatform", "$(Platform)")
                    .Property("Platform", defaultPlatform, condition: "'$(Platform)' == ''")
                    .Property("Platforms", platforms)
                    .Target("GetTargetFrameworks", returns: "@(_ThisProjectBuildMetadata)")
                        .ItemInclude(
                            "_ThisProjectBuildMetadata",
                            "$(MSBuildProjectFullPath)",
                            metadata: new Dictionary<string, string>
                            {
                                ["Platform"] = "$(Platform)",
                                ["Platforms"] = "$(Platforms)",
                            })
                    .Target(target)
                        .TaskMessage($"{name}: Platform='$(GlobalPlatform)'", MessageImportance.High)
                    .Save();
            }

            ProjectCreator anyCpuProject = CreateProject("AnyCpu", "AnyCPU", "AnyCPU");
            ProjectCreator multiPlatformProject = CreateProject("MultiPlatform", "x86;x64", "x86");
            ProjectCreator setPlatformProject = CreateProject("SetPlatform", "AnyCPU;x86;x64", "AnyCPU");
            ProjectCreator anyCpuWithUndefineProject = CreateProject("AnyCpuWithUndefine", "AnyCPU", "AnyCPU");
            ProjectCreator anyCpuFallbackWithUndefineProject = CreateProject("AnyCpuFallbackWithUndefine", "AnyCPU;x86", "x86");
            ProjectCreator noGetTargetFrameworksProject = ProjectCreator.Create(path: GetTempFile(Path.Combine("NoGetTargetFrameworks", "NoGetTargetFrameworks.proj")), defaultTargets: "Build")
                .Property("GlobalPlatform", "$(Platform)")
                .Target(target)
                    .TaskMessage("NoGetTargetFrameworks: Platform='$(GlobalPlatform)'", MessageImportance.High)
                .Save();

            ProjectCreator traversalProject = ProjectCreator.Templates.TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    customAction: creator =>
                    {
                        creator
                            .Property("EnableDynamicPlatformResolution", enableDynamicPlatformResolution.ToString())
                            .ItemProjectReference(anyCpuProject)
                            .ItemProjectReference(multiPlatformProject)
                            .ItemProjectReference(setPlatformProject)
                            .ItemProjectReference(setPlatformProject, metadata: new Dictionary<string, string> { ["SetPlatform"] = "Platform=x86" })
                            .ItemProjectReference(anyCpuWithUndefineProject, metadata: new Dictionary<string, string> { ["UndefineProperties"] = "Unused" })
                            .ItemProjectReference(anyCpuFallbackWithUndefineProject, metadata: new Dictionary<string, string> { ["UndefineProperties"] = "Unused" })
                            .ItemProjectReference(noGetTargetFrameworksProject);
                    })
                .Save();

            BuildOutput buildOutput = BuildTraversalWithPlatformX64(traversalProject, target, isGraphBuild);

            buildOutput.Messages.High.Where(i => i.Contains("Platform=")).ShouldBe(
                enableDynamicPlatformResolution
                    ? new[] { "AnyCpu: Platform=''", "MultiPlatform: Platform='x64'", "SetPlatform: Platform='x64'", "SetPlatform: Platform='x86'", "AnyCpuWithUndefine: Platform=''", "AnyCpuFallbackWithUndefine: Platform='AnyCPU'", "NoGetTargetFrameworks: Platform=''" }
                    : new[] { "AnyCpu: Platform='x64'", "MultiPlatform: Platform='x64'", "SetPlatform: Platform='x64'", "SetPlatform: Platform='x86'", "AnyCpuWithUndefine: Platform='x64'", "AnyCpuFallbackWithUndefine: Platform='x64'", "NoGetTargetFrameworks: Platform='x64'" },
                ignoreOrder: true,
                customMessage: buildOutput.GetConsoleLog());

            buildOutput.Warnings.ShouldBeEmpty(buildOutput.GetConsoleLog());
        }

        [Fact]
        public void FailedPlatformNegotiationKeepsTraversalPlatform()
        {
            ProjectCreator multiPlatformProject = ProjectCreator.Create(path: GetTempFile(Path.Combine("MultiPlatform", "MultiPlatform.proj")), defaultTargets: "Build")
                .Property("GlobalPlatform", "$(Platform)")
                .Property("Platform", "x86", condition: "'$(Platform)' == ''")
                .Property("Platforms", "x86;x64")
                .Target("GetTargetFrameworks", returns: "@(_ThisProjectBuildMetadata)")
                    .ItemInclude(
                        "_ThisProjectBuildMetadata",
                        "$(MSBuildProjectFullPath)",
                        metadata: new Dictionary<string, string>
                        {
                            ["Platform"] = "$(Platform)",
                            ["Platforms"] = "$(Platforms)",
                        })
                .Target("Build")
                    .TaskMessage("MultiPlatform: Platform='$(GlobalPlatform)'", MessageImportance.High)
                .Save();

            ProjectCreator brokenProject = ProjectCreator.Create(path: GetTempFile(Path.Combine("Broken", "Broken.proj")), defaultTargets: "Build")
                .Target("GetTargetFrameworks")
                    .TaskError("GetTargetFrameworks failed")
                .Target("Build")
                .Save();

            ProjectCreator
                .Templates
                .TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    projectCollection: new ProjectCollection(new Dictionary<string, string> { ["Platform"] = "x64" }),
                    customAction: creator => creator
                        .Property("EnableDynamicPlatformResolution", bool.TrueString)
                        .Property("ContinueOnError", bool.TrueString)
                        .ItemProjectReference(multiPlatformProject)
                        .ItemProjectReference(brokenProject))
                .Save()
                .TryBuild("Build", out bool _, out BuildOutput buildOutput);

            buildOutput.Messages.High.ShouldContain("MultiPlatform: Platform='x64'", buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("Pack", false)]
        [InlineData("Pack", true)]
        [InlineData("Publish", false)]
        [InlineData("Publish", true)]
        public void NegotiatedPlatformIsUsedByPackAndPublish(string target, bool isGraphBuild)
        {
            ProjectCreator anyCpuFallbackProject = ProjectCreator.Create(path: GetTempFile(Path.Combine("AnyCpuFallback", "AnyCpuFallback.proj")), defaultTargets: "Build")
                .Property("GlobalPlatform", "$(Platform)")
                .Property("Platform", "x86", condition: "'$(Platform)' == ''")
                .Property("Platforms", "AnyCPU;x86")
                .Target("GetTargetFrameworks", returns: "@(_ThisProjectBuildMetadata)")
                    .ItemInclude(
                        "_ThisProjectBuildMetadata",
                        "$(MSBuildProjectFullPath)",
                        metadata: new Dictionary<string, string>
                        {
                            ["Platform"] = "$(Platform)",
                            ["Platforms"] = "$(Platforms)",
                        })
                .Target("Build")
                .Target(target)
                    .TaskMessage("AnyCpuFallback: Platform='$(GlobalPlatform)'", MessageImportance.High)
                .Save();

            ProjectCreator traversalProject = ProjectCreator.Templates.TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    customAction: creator => creator
                        .Property("EnableDynamicPlatformResolution", bool.TrueString)
                        .ItemProjectReference(anyCpuFallbackProject))
                .Save();

            BuildOutput buildOutput = BuildTraversalWithPlatformX64(traversalProject, target, isGraphBuild);

            buildOutput.Messages.High.ShouldContain("AnyCpuFallback: Platform='AnyCPU'", buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData(null, null, "Win32")]
        [InlineData("false", null, "")]
        [InlineData(null, "x86=ARM64", "ARM64")]
        public void NativeProjectReferencePlatformUsesDefaultLookupTable(string useDefaultPlatformLookupTables, string platformLookupTableMetadata, string expectedPlatform)
        {
            ProjectCreator nativeProject = ProjectCreator.Create(path: GetTempFile(Path.Combine("Native", "Native.vcxproj")), defaultTargets: "Build")
                .Property("GlobalPlatform", "$(Platform)")
                .Property("Platform", "x64", condition: "'$(Platform)' == ''")
                .Target("GetTargetFrameworks", returns: "@(_ThisProjectBuildMetadata)")
                    .ItemInclude(
                        "_ThisProjectBuildMetadata",
                        "$(MSBuildProjectFullPath)",
                        metadata: new Dictionary<string, string>
                        {
                            ["IsVcxOrNativeProj"] = "true",
                            ["Platform"] = "$(Platform)",
                            ["Platforms"] = "Win32;x64;ARM64",
                        })
                .Target("Build")
                    .TaskMessage("Native: Platform='$(GlobalPlatform)'", MessageImportance.High)
                .Save();

            ProjectCreator
                .Templates
                .TraversalProject(
                    path: GetTempFile("dirs.proj"),
                    projectCollection: new ProjectCollection(new Dictionary<string, string> { ["Platform"] = "x86" }),
                    customAction: creator =>
                    {
                        creator
                            .Property("EnableDynamicPlatformResolution", bool.TrueString)
                            .Property("UseDefaultPlatformLookupTables", useDefaultPlatformLookupTables)
                            .ItemProjectReference(nativeProject, metadata: platformLookupTableMetadata == null ? null : new Dictionary<string, string> { ["PlatformLookupTable"] = platformLookupTableMetadata });
                    })
                .Save()
                .TryBuild("Build", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());

            buildOutput.Messages.High.ShouldContain($"Native: Platform='{expectedPlatform}'", buildOutput.GetConsoleLog());

            if (expectedPlatform == string.Empty)
            {
                buildOutput.Warnings.ShouldHaveSingleItem(buildOutput.GetConsoleLog()).ShouldContain("Native.vcxproj");
            }
            else
            {
                buildOutput.Warnings.ShouldBeEmpty(buildOutput.GetConsoleLog());
            }
        }

        [Fact]
        public void TraversalsCanSkipProjects()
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

            ProjectCreator.Templates
                .TraversalProject(new string[] { projectA, projectB }, path: GetTempFile("dirs.proj"))
                .Property("TraversalSkipUnsupportedProjects", bool.TrueString)
                .TryBuild("Build", out bool result, out BuildOutput buildOutput, out IDictionary<string, TargetResult> targetOutputs);

            result.ShouldBeTrue();

            buildOutput.Messages.High.ShouldContain(i => i.Contains("Project B is skipped!"), buildOutput.GetConsoleLog());

            targetOutputs.TryGetValue("Build", out TargetResult buildTargetResult).ShouldBeTrue();

            buildTargetResult.Items.ShouldHaveSingleItem()
                .ItemSpec.ShouldBe(Path.Combine("bin", "ProjectA.dll"));
        }

        [Theory]
        [InlineData("Build")]
        [InlineData("Clean")]
        [InlineData("Pack")]
        [InlineData("Publish")]
        [InlineData("PublishContainer")]
        [InlineData("Test")]
        [InlineData("VSTest")]
        public void TraversalTargetsRun(string target)
        {
            string[] projects = new[]
            {
                ProjectCreator.Templates.LogsMessage("BF0C6E1044514FE3AE4B78EC308D6F45", MessageImportance.High, targetName: target, path: GetTempFileWithExtension(".proj"))
                    .Save(),
                ProjectCreator.Templates.LogsMessage("40869F4000B44D75A52AB305F24E0FDB", MessageImportance.High, targetName: target, path: GetTempFileWithExtension(".proj"))
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    path: GetTempFile("dirs.proj"))
                .Save()
                .TryBuild(target, out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());

            buildOutput.Messages.High.ShouldContain(i => string.Equals(i, "BF0C6E1044514FE3AE4B78EC308D6F45") || string.Equals(i, "40869F4000B44D75A52AB305F24E0FDB"), buildOutput.GetConsoleLog());
        }

        [Theory]
        [InlineData("Build")]
        [InlineData("Clean")]
        [InlineData("Rebuild")]
        [InlineData("Pack")]
        [InlineData("Publish")]
        [InlineData("PublishContainer")]
        [InlineData("Test")]
        [InlineData("VSTest")]
        public void TraversalTargetsShouldBeConditionedOnIsGraphBuild(string target)
        {
            ProjectTargetInstance traversalTarget = ProjectCreator
                .Templates
                .TraversalProject(
                    null,
                    GetTempFile("dirs.proj"))
                .Save()
                .Project.Targets.Values.FirstOrDefault(t => t.Name.Equals(target, StringComparison.OrdinalIgnoreCase));

            traversalTarget.ShouldNotBeNull();

            traversalTarget.Condition
                .Replace(" ", string.Empty)
                .Replace('\"', '\'')
                .ShouldContain("'$(IsGraphBuild)'!='true'");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Debug")]
        [InlineData("Release")]
        [InlineData("Random")]
        public void WorksWhenConfigurationSpecified(string configuration)
        {
            Dictionary<string, string> globalProperties = new Dictionary<string, string>
            {
                ["DesignTimeBuild"] = "true",
            };

            if (!string.IsNullOrWhiteSpace(configuration))
            {
                globalProperties.Add("Configuration", configuration);
            }

            string[] projects = new[]
            {
                ProjectCreator.Templates.SdkCsproj(path: GetTempFileWithExtension(".csproj"))
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    path: GetTempFile("dirs.proj"),
                    projectCollection: new ProjectCollection(globalProperties))
                .Save()
                .TryBuild("Clean", out bool result, out BuildOutput buildOutput);

            result.ShouldBeTrue(buildOutput.GetConsoleLog());
        }

        [Fact]
        public void StaticGraphBuildAndRestoreSucceed()
        {
            string[] projects = new[]
            {
                ProjectCreator.Templates.SdkCsproj(
                        path: Path.Combine(TestRootPath, "ProjectA", "ProjectA.csproj"))
                    .Save(),
            }.Select(i => i.FullPath).ToArray();

            var traversalProject = ProjectCreator
                .Templates
                .TraversalProject(
                    projects,
                    path: GetTempFile("dirs.proj"),
                    customAction: creator => creator.Property("TargetFrameworks", "netstandard2.1"))
                .Save();

            using (BuildManager buildManager = new BuildManager())
            using (ProjectCollection projectCollection = new ProjectCollection())
            {
                try
                {
                    BuildOutput buildOutput = BuildOutput.Create();

                    buildManager.BeginBuild(
                        new BuildParameters(projectCollection)
                        {
                            Loggers = new ILogger[] { buildOutput },
                            IsolateProjects = true,
                        });

                    var graphRestoreRequestData = new GraphBuildRequestData(
                        projectGraphEntryPoints: new[]
                        {
                            new ProjectGraphEntryPoint(
                                traversalProject.FullPath,
                                globalProperties: new Dictionary<string, string>
                                {
                                    ["RestoreUseStaticGraphEvaluation"] = "true",
                                }),
                        },
                        targetsToBuild: new[] { "Restore" });

                    var graphBuildRequestData = new GraphBuildRequestData(
                        projectGraphEntryPoints: new[] { new ProjectGraphEntryPoint(traversalProject.FullPath, new Dictionary<string, string>()) },
                        targetsToBuild: new[] { "Build" });

                    var graphRestoreResult = buildManager.BuildRequest(graphRestoreRequestData);
                    var graphBuildResult = buildManager.BuildRequest(graphBuildRequestData);

                    graphRestoreResult.OverallResult.ShouldBe(BuildResultCode.Success, buildOutput.GetConsoleLog());
                    graphBuildResult.OverallResult.ShouldBe(BuildResultCode.Success, buildOutput.GetConsoleLog());
                }
                finally
                {
                    buildManager.EndBuild();
                }
            }
        }

        private static BuildOutput BuildTraversalWithPlatformX64(ProjectCreator traversalProject, string target, bool isGraphBuild)
        {
            BuildOutput buildOutput = BuildOutput.Create();
            Dictionary<string, string> globalProperties = new Dictionary<string, string> { ["Platform"] = "x64" };

            using (BuildManager buildManager = new BuildManager())
            using (ProjectCollection projectCollection = new ProjectCollection())
            {
                try
                {
                    buildManager.BeginBuild(new BuildParameters(projectCollection) { Loggers = new ILogger[] { buildOutput } });

                    BuildResultCode result = isGraphBuild
                        ? buildManager.BuildRequest(new GraphBuildRequestData(new[] { new ProjectGraphEntryPoint(traversalProject.FullPath, globalProperties) }, targetsToBuild: new[] { target })).OverallResult
                        : buildManager.BuildRequest(new BuildRequestData(traversalProject.FullPath, globalProperties, toolsVersion: null, targetsToBuild: new[] { target }, hostServices: null)).OverallResult;

                    result.ShouldBe(BuildResultCode.Success, buildOutput.GetConsoleLog());
                }
                finally
                {
                    buildManager.EndBuild();
                }
            }

            return buildOutput;
        }
    }
}