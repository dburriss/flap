# How to take the version from the build

`Command.version` takes a string. To keep that string in one place, the project file, generate an F# constant from it at build time.

Flap does not read `AssemblyInformationalVersion` for you: that needs reflection (`Assembly.GetCustomAttribute`), which the library avoids so it stays Native AOT and Fable compatible. A generated constant needs no reflection at all, and works in a trimmed or AOT-published app.

## Generate the constant

In the `.fsproj`, set the version once, include a generated file before the code that uses it, and write that file before compiling:

```xml
<PropertyGroup>
  <Version>1.4.0</Version>
</PropertyGroup>

<ItemGroup>
  <!-- Must come before Program.fs -->
  <Compile Include="$(BaseIntermediateOutputPath)BuildInfo.g.fs" />
  <Compile Include="Program.fs" />
</ItemGroup>

<Target Name="GenerateBuildInfo" BeforeTargets="BeforeBuild;CoreCompile">
  <PropertyGroup>
    <BuildInfoFile>$(BaseIntermediateOutputPath)BuildInfo.g.fs</BuildInfoFile>
    <BuildInfoRevision Condition="'$(SourceRevisionId)' != ''"> ($(SourceRevisionId))</BuildInfoRevision>
  </PropertyGroup>
  <ItemGroup>
    <BuildInfoLine Include="module internal BuildInfo" />
    <BuildInfoLine Include="[&lt;Literal&gt;]" />
    <BuildInfoLine Include="let Version = &quot;$(Version)&quot;" />
    <BuildInfoLine Include="[&lt;Literal&gt;]" />
    <BuildInfoLine Include="let LongVersion = &quot;$(Version)$(BuildInfoRevision)&quot;" />
  </ItemGroup>
  <WriteLinesToFile File="$(BuildInfoFile)" Lines="@(BuildInfoLine)" Overwrite="true" WriteOnlyWhenDifferent="true" />
</Target>
```

Then use it:

```fsharp
Command.create "myapp"
|> Command.version BuildInfo.Version            // -V:        myapp 1.4.0
|> Command.longVersion BuildInfo.LongVersion    // --version: myapp 1.4.0 (4f2c1a)
|> Command.propagateVersion                      // subcommands answer -V too
```

`dotnet build -p:Version=2.5.0 -p:SourceRevisionId=$(git rev-parse --short HEAD)` changes both. CI usually passes the version this way, so the file never has to be edited for a release.

## Notes

- The file is written to `obj/`, not the source tree, so there is nothing to commit. `WriteOnlyWhenDifferent` keeps incremental builds incremental.
- Do not put a build date in it unless you want non-reproducible builds.
- The same `<Version>` becomes the assembly's version, so there is still only one number to bump.
- The target runs on .NET builds. `dotnet fable` cracks the project without running targets, so for a Fable app commit the generated file (or generate it with a script before `dotnet fable`) and keep it in the `Compile` list.

The [`Flap.Help` sample](../../samples/Flap.Help) does exactly this; [Customize help](customize-help.md#version) covers `Command.longVersion` and `Command.propagateVersion`.
