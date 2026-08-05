using System;
using System.Collections.Generic;

namespace ALLverlay.Core.Services;

public sealed record MinecraftLogEvent(LogEventKind Kind, string? Nick, string Raw, DateTimeOffset Time, string SourcePath, string? Value = null, IReadOnlyList<string>? Nicks = null);
