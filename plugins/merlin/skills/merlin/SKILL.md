---
name: merlin
description: Write web apps and APIs in C# with Merlin, the small Hono-like web framework for .NET (NuGet package Merlin). Use when a project references Merlin, when code has `using Merlin;`, `new App(args)`, `app.Router.Map`, `Reply.Json`, `req.Route<T>`, `Hook` or `.plume` templates, or when the user asks to create, change, test or debug a Merlin app, route, handler, hook or template.
---

# Writing Merlin apps

How to write a Merlin app is in a skill inside the NuGet package, so that it matches the version the project uses. Read it before you write or change any code: Merlin isn't minimal APIs or MVC, and its API differs between versions.

1. **For a new app, create the project.** Merlin needs the .NET 11 SDK. Start from a console project, not a web one:

   ```bash
   dotnet new console -o MyApp
   cd MyApp
   dotnet add package Merlin --prerelease
   ```

2. **Find the version of Merlin, and the packages folder.** In the project's folder, run each of these. The version is the one under "Resolved":

   ```bash
   dotnet restore
   dotnet list package
   dotnet nuget locals global-packages --list
   ```

3. **Read the whole of** `<packages folder>/merlin/<version>/skills/merlin/SKILL.md`, and follow it. Versions up to 1.0.0-rc.2 don't have this file: for those, go to "If the package has no skill" below.

The packages folder is outside the project, so you may need the user's permission to read it. If you can't, read the same file at `https://raw.githubusercontent.com/bfren/merlin/v<version>/src/Merlin/skills/merlin/SKILL.md`. If you can't read that either, stop and tell the user: don't guess at the API.

Read it again if the project moves to another version of Merlin.

## If the package has no skill

Don't update Merlin to get the skill unless the user asks. Use what matches the version instead:

1. **The docs**: start at `https://raw.githubusercontent.com/bfren/merlin/v<version>/docs/README.md`, which links to a page for each area. A version from before 1.0.0-rc.1 only has `https://raw.githubusercontent.com/bfren/merlin/v<version>/README.md`.
2. **The package's reference**, which has every public member: `<packages folder>/merlin/<version>/lib/net11.0/Merlin.xml`. Search it for a name, such as `Merlin.Replies.Reply.File`.
