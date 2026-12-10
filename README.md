# merlin

## Garbage collection

An app that references Merlin gets server GC, as `Microsoft.NET.Sdk.Web` gives it, unless the app sets `ServerGarbageCollection` itself. On .NET 11 server GC also turns on DATAS, which keeps the heap small when the app is quiet. To leave the GC as the SDK sets it, add `<MerlinGcDefaults>false</MerlinGcDefaults>` to the app's project. Test projects that reference Merlin get server GC too.
