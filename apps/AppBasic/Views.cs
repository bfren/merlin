// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Plume;
using Wrap;

namespace AppBasic;

[TemplateBase]
internal static partial class Views
{
	[Template]
	internal static partial Html Index(string name, Maybe<string> text);
}
