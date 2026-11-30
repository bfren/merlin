// Merlin Test Applications
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using System.Runtime;
using System.Text.Json.Serialization;

/// <summary>
/// Values the benchmark apps return from their probe endpoints.
/// </summary>
internal static class Probe
{
	/// <summary>
	/// Bytes allocated by every thread since the process started, for <c>/__alloc</c>.
	/// </summary>
	public static string Allocated() =>
		GC.GetTotalAllocatedBytes(true).ToString(CultureInfo.InvariantCulture);

	/// <summary>
	/// GC mode and heap size, for <c>/__gc</c>.
	/// </summary>
	public static string Gc()
	{
		var info = GC.GetGCMemoryInfo();
		return string.Create(
			CultureInfo.InvariantCulture,
			$"server={GCSettings.IsServerGC} datas={AppContext.GetData("System.GC.DynamicAdaptationMode") ?? "unset"} committedMB={info.TotalCommittedBytes / 1048576} heapMB={info.HeapSizeBytes / 1048576}"
		);
	}
}

internal sealed record Greeting(string Message);

internal sealed record Post(int Id, string Title);

[JsonSerializable(typeof(Greeting))]
[JsonSerializable(typeof(Post))]
internal sealed partial class BenchJson : JsonSerializerContext;
