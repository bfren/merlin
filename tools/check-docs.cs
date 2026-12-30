// Merlin: Tools
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

// Builds and runs the examples in README.md, docs/*.md and the agent skill in the package, and compares each curl with
// the output shown below it.
// Run it from the root of the repository, with bash and curl on the path:
//
//   dotnet run --file tools/check-docs.cs
//
// How it reads a page that has C# on it:
//
// - A csharp block with "await app.RunAsync();" is a whole Program.cs, and starts a new app. Later blocks add to
//   it: types go at the end of the file, and anything else goes above that line.
// - If the line above a block starts with a file name, such as `Views/Views.cs`, the block is that file.
// - If the line below an added block has `using X;` in it, the app gets that using as well.
// - A block with "// MERLIN001:" in it must fail to build with that error, and one with "app.Router.Base(" changes
//   every path. Each gets an app of its own, made from the page's first one.
// - A bash block can set up a project (dotnet new, dotnet add), start the app (dotnet run) or call it (curl).
//
// A csharp or bash block that fits none of these is an error, so that no example is left out without anyone noticing.

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

const string start =
	"await app.RunAsync();";

const string program =
	"MyApp/Program.cs";

const string project =
	"MyApp/MyApp.csproj";

var root = Directory.GetCurrentDirectory();
var bash = GetBash();
var work = Directory.CreateTempSubdirectory("merlin-docs-").FullName;
Console.WriteLine($"Working in {work}");

// the examples use the package, as a reader would, so this checks what is packed as well; an empty LocalPackPath stops
// the pack pushing to the feed in Local.pack.props (#241)
Require(Bash(
	root,
	$"dotnet pack src/Merlin/Merlin.csproj -c Release -o '{work}/feed' -p:LocalPackPath= --nologo -v q"
));
File.Copy("global.json", $"{work}/global.json");
File.WriteAllText($"{work}/nuget.config", """
	<configuration>
	  <config>
	    <!-- a cache of its own, so an earlier build of the same version can't be used -->
	    <add key="globalPackagesFolder" value="./.packages" />
	  </config>
	  <packageSources>
	    <clear />
	    <add key="packed" value="./feed" />
	    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
	  </packageSources>
	  <packageSourceMapping>
	    <packageSource key="packed"><package pattern="Merlin" /></packageSource>
	    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
	  </packageSourceMapping>
	</configuration>
	""");

// every app starts as the project that the quickstart creates
var quickstart = Read("README.md").First(b => b.Lang == "bash").Code;
Require(Bash(work, quickstart));

string[] pages =
[
	"README.md",
	.. Directory.GetFiles("docs", "*.md").Order(StringComparer.Ordinal),
	// src/Merlin/skills/merlin/SKILL.md, read from the restored package, so this fails if it isn't packed
	Directory.GetFiles($"{work}/.packages/merlin", "SKILL.md", SearchOption.AllDirectories).Single()
];
var examples = pages.SelectMany(GetExamples).ToList();
var failed = 0;

foreach (var (number, example) in examples.Index())
{
	var problems = Check(example, $"{work}/{number + 1}");
	failed += problems.Count > 0 ? 1 : 0;
	Console.WriteLine($"{(problems.Count > 0 ? "FAIL" : "ok  ")} {example.Where} ({example.Summary})");
	problems.ForEach(Console.WriteLine);
}

if (failed > 0 || examples.Count == 0)
{
	Console.WriteLine($"{failed} of {examples.Count} examples failed. Their files are in {work}");
	return 1;
}

Console.WriteLine($"All {examples.Count} examples build and run, and {examples.Sum(e => e.Curls.Count)} curls match.");
Directory.Delete(work, recursive: true);
return 0;

static List<Block> Read(string page)
{
	var lines = File.ReadAllLines(page);
	var blocks = new List<Block>();
	for (var i = 0; i < lines.Length; i++)
	{
		if (!lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
		{
			continue;
		}

		var open = i;
		var end = Array.FindIndex(lines, open + 1, l => l == "```");
		if (lines[open][0] != '`' || end < 0)
		{
			throw new InvalidOperationException(
				$"{page}:{open + 1}: a code block must not be indented, and must be closed.");
		}

		i = end;
		blocks.Add(new(
			$"{page}:{open + 1}",
			lines[open][3..].Trim(),
			lines[..open].LastOrDefault(l => l.Length > 0, ""),
			lines[(end + 1)..].FirstOrDefault(l => l.Length > 0, ""),
			string.Join('\n', lines[(open + 1)..end])
		));
	}

	return blocks;
}

List<Example> GetExamples(string page)
{
	var blocks = Read(page);
	var found = new List<Example>();
	if (!blocks.Exists(b => b.Lang == "csharp"))
	{
		Console.WriteLine($"skip {page} (no C#)");
		return found;
	}

	// the app that a block adds to; a block with an app of its own leaves it as it is
	var current = new Example(blocks[0].Where);
	var setup = new List<string>();

	foreach (var (i, block) in blocks.Index())
	{
		var file = Regex.Match(block.Above, @"^`([\w./]+\.(?:cs|plume))`").Groups[1].Value;
		var error = Regex.Match(block.Code, @"// (MERLIN\d+):").Groups[1].Value;

		switch (block.Lang)
		{
			case "csharp" or "html" when file.Length > 0:
				current.Files[file.StartsWith("MyApp", StringComparison.Ordinal) ? file : $"MyApp/{file}"] = block.Code;
				Keep(current);
				break;

			case "csharp" when IsWhole(block):
				current = new(block.Where) { Files = { [program] = block.Code } };
				current.Setup.AddRange(setup);
				setup.Clear();
				Keep(current);
				break;

			case "csharp" when error.Length > 0 || block.Code.Contains("app.Router.Base(", StringComparison.Ordinal):
				var own = new Example(block.Where)
				{
					Error = error,
					Files = { [program] = blocks.First(IsWhole).Code }
				};
				Add(own, block);
				Keep(own);
				break;

			case "csharp":
				Add(current, block);
				break;

			case "xml" when Regex.IsMatch(block.Above, $"to `{project}`"):
				current.ProjectXml.Add(block.Code);
				break;

			case "bash" when block.Code == quickstart:
				break;

			case "bash" when Regex.IsMatch(block.Code, "^curl ", RegexOptions.Multiline) && found.Contains(current):
				current.Curls.AddRange(GetCurls(block));
				break;

			// packages are added before the app that needs them is shown, or after it if there is no other app
			case "bash" when Regex.IsMatch(block.Code, "^dotnet (new|add) ", RegexOptions.Multiline):
				var next = blocks.Skip(i).Any(b => b.Lang == "csharp" && IsWhole(b));
				(next ? setup : current.Setup).Add(block.Code);
				break;

			// with a test project, this is the command that runs the tests
			case "bash" when block.Code.Contains("dotnet run", StringComparison.Ordinal) && found.Contains(current):
				current.Start = current.TestProject.Length > 0 ? current.Start : block.Code;
				break;

			case "bash":
				throw new InvalidOperationException(
					$"{block.Where}: check-docs.cs doesn't know what to do with this block.");

			default:
				Console.WriteLine($"skip {block.Where} ({block.Lang})");
				break;
		}
	}

	return found;

	void Keep(Example example)
	{
		if (!found.Contains(example))
		{
			found.Add(example);
		}
	}
}

static bool IsWhole(Block block) =>
	block.Code.Contains(start, StringComparison.Ordinal);

static void Add(Example example, Block block)
{
	if (!example.Files.TryGetValue(program, out var code))
	{
		throw new InvalidOperationException($"{block.Where}: there is no Program.cs above this block to add it to.");
	}

	code = Regex.IsMatch(block.Code, @"^(\[|public |internal )")
		? $"{code}\n\n{block.Code}"
		: code.Replace(start, $"{block.Code}\n\n{start}", StringComparison.Ordinal);

	var usings = Regex.Matches(block.Below, "`(using [^`]+;)`")
		.Select(m => m.Groups[1].Value)
		.Where(u => !code.Split('\n').Contains(u));

	example.Files[program] = string.Concat(usings.Select(u => $"{u}\n")) + code;
}

static List<Curl> GetCurls(Block block)
{
	var curls = new List<Curl>();
	foreach (var line in block.Code.Split('\n').Where(l => l.Length > 0))
	{
		if (line.StartsWith("curl ", StringComparison.Ordinal))
		{
			curls.Add(new(line, []));
		}
		else if (line[0] == '#' && curls.Count > 0)
		{
			curls[^1].Output.Add(line.StartsWith("# ", StringComparison.Ordinal) ? line[2..] : line[1..]);
		}
		else
		{
			throw new InvalidOperationException($"{block.Where}: '{line}' is neither a curl nor its output.");
		}
	}

	return curls.TrueForAll(c => c.Output.Count > 0)
		? curls
		: throw new InvalidOperationException($"{block.Where}: a curl has no output below it.");
}

List<string> Check(Example example, string folder)
{
	_ = Directory.CreateDirectory($"{folder}/MyApp");
	File.Copy($"{work}/{project}", $"{folder}/{project}");

	foreach (var setup in example.Setup)
	{
		var inFolder = setup.Contains("dotnet new ", StringComparison.Ordinal) ? folder : $"{folder}/MyApp";
		if (Bash(inFolder, setup) is { Exit: not 0 } result)
		{
			return [result.Output];
		}
	}

	foreach (var (name, code) in example.Files)
	{
		var path = $"{folder}/{name}";
		_ = Directory.CreateDirectory(Path.Combine(path, ".."));
		File.WriteAllText(path, $"{code}\n");
	}

	var xml = File.ReadAllText($"{folder}/{project}");
	var added = string.Join('\n', example.ProjectXml);
	File.WriteAllText(
		$"{folder}/{project}",
		xml.Replace("</Project>", $"{added}\n</Project>", StringComparison.Ordinal)
	);

	if (example.Error.Length > 0)
	{
		var (exit, output) = Bash($"{folder}/MyApp", "dotnet build --nologo");
		var errors = Regex.Matches(output, @"error (\w+):").Select(m => m.Groups[1].Value).Distinct();
		return exit != 0 && errors.SequenceEqual([example.Error])
			? []
			: [$"It should fail to build with {example.Error} and no other error:\n{output}"];
	}

	var app = Bash($"{folder}/MyApp", GetScript(example, GetFreePort()));
	if (app.Exit != 0)
	{
		var log = $"{folder}/app.log";
		return [app.Output, File.Exists(log) ? File.ReadAllText(log) : "The app didn't start."];
	}

	var problems = new List<string>();
	foreach (var (i, curl) in example.Curls.Index())
	{
		var expected = string.Join('\n', curl.Output);
		var actual = File.ReadAllText($"{folder}/{i}.out").TrimEnd('\n');
		if (actual != expected)
		{
			problems.Add($"{curl.Command}\n--- the page shows\n{expected}\n--- the app sends\n{actual}");
		}
	}

	if (example.TestProject.Length > 0)
	{
		var tests = Bash($"{folder}/{example.TestProject}", "dotnet build -warnaserror --nologo -v q\ndotnet run");
		// xUnit exits 0 when it finds no tests, so the summary has to count at least one
		if (tests.Exit != 0 || !Regex.IsMatch(tests.Output, "Total: [1-9]"))
		{
			problems.Add(tests.Output);
		}
	}

	return problems;
}

// Starts the app with the page's own commands, on a free port, and saves what each curl gets. It is all one script, so
// that a variable set before the app starts can be used in a curl.
static string GetScript(Example example, int port)
{
	var lines = example.Start.Split('\n');
	var run = Array.FindIndex(lines, l => l.Contains("dotnet run", StringComparison.Ordinal));
	// not dotnet run, which would leave the app running when it is killed
	var command = Regex.Replace(lines[run], "dotnet run( --)?", "dotnet bin/Debug/net*/MyApp.dll");
	var curls = example.Curls.Select((c, i) =>
		$"{c.Command.Replace("localhost:5000", $"localhost:{port}", StringComparison.Ordinal)} > ../{i}.out");

	return $$"""
		{{string.Join('\n', lines[..run])}}
		dotnet build -warnaserror --nologo -v q
		{{command}} --urls http://localhost:{{port}} > ../app.log 2>&1 &
		app=$!
		trap 'kill $app 2> /dev/null' EXIT
		curl() { command curl -sS --max-time 30 "$@"; }
		for _ in {1..300}; do
			kill -0 $app
			if curl -o /dev/null localhost:{{port}} 2> /dev/null; then break; fi
			sleep 0.1
		done
		{{string.Join('\n', curls)}}
		kill -0 $app
		""";
}

static int GetFreePort()
{
	using var listener = new TcpListener(IPAddress.Loopback, 0);
	listener.Start();
	return ((IPEndPoint)listener.LocalEndpoint).Port;
}

// On Windows, "bash" can start WSL's, which can't use Windows paths, so this finds the one that comes with Git (#241).
static string GetBash()
{
	if (!OperatingSystem.IsWindows())
	{
		return "bash";
	}

	var info = new ProcessStartInfo("git", ["--exec-path"]) { RedirectStandardOutput = true };
	using var process = new Process { StartInfo = info };
	_ = process.Start();
	var folder = process.StandardOutput.ReadToEnd().Trim();
	process.WaitForExit();

	// from <Git>/ucrt64/libexec/git-core; not usr/bin/bash.exe, which doesn't put Git's tools on the path
	var path = Path.GetFullPath($"{folder}/../../../bin/bash.exe");
	return File.Exists(path)
		? path
		: throw new InvalidOperationException($"This needs the bash from Git for Windows, but {path} isn't there.");
}

Result Bash(string folder, string script)
{
	// to a file, not a pipe: build servers outlive the script and would hold a pipe open
	var log = $"{work}/bash.log";
	var info = new ProcessStartInfo(bash, ["-c", $"exec > '{log}' 2>&1\nset -euo pipefail\n{script}"])
	{
		WorkingDirectory = folder,
		Environment =
		{
			["DOTNET_NOLOGO"] = "true",
			// on Windows, an MSBuild process kept for reuse would stop the work folder being deleted (#241)
			["MSBUILDDISABLENODEREUSE"] = "1",
			// where dotnet user-secrets and user-jwts look first, so they leave nothing in the home folder
			["APPDATA"] = $"{work}/appdata"
		}
	};

	using var process = new Process { StartInfo = info };
	_ = process.Start();
	process.WaitForExit();
	return new(process.ExitCode, File.ReadAllText(log));
}

static void Require(Result result)
{
	if (result.Exit != 0)
	{
		throw new InvalidOperationException(result.Output);
	}
}

internal sealed record class Block(string Where, string Lang, string Above, string Below, string Code);

internal sealed record class Curl(string Command, List<string> Output);

internal sealed record class Result(int Exit, string Output);

internal sealed class Example(string where)
{
	internal string Where { get; } =
		where;

	// paths start from the folder that holds MyApp
	internal Dictionary<string, string> Files { get; } =
		[];

	internal List<string> Setup { get; } =
		[];

	internal List<string> ProjectXml { get; } =
		[];

	internal List<Curl> Curls { get; } =
		[];

	internal string Start { get; set; } =
		"dotnet run";

	// the only error the build should give, or empty if it should work
	internal string Error { get; init; } =
		"";

	internal string TestProject =>
		Setup
			.Select(s => Regex.Match(s, @"^dotnet new \w+ -o (\S+)").Groups[1].Value)
			.FirstOrDefault(p => p.Length > 0, "");

	internal string Summary =>
		Error.Length > 0 ? $"fails to build with {Error}"
		: TestProject.Length > 0 ? $"curls: {Curls.Count}, and its tests"
		: $"curls: {Curls.Count}";
}
