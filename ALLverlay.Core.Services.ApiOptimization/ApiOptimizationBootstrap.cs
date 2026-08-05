using System;

namespace ALLverlay.Core.Services.ApiOptimization;

public static class ApiOptimizationBootstrap
{
	public static readonly EndpointRequestGate EndpointGate = new EndpointRequestGate(TimeSpan.FromSeconds(60.0));

	public static readonly RoomApiCacheService RoomCache = new RoomApiCacheService(EndpointGate);

	public static readonly BlockTabAnalysisLock BlockTabLock = new BlockTabAnalysisLock(TimeSpan.FromSeconds(1.5));
}
