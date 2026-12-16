namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>
/// The tests of the alert inbox count and list alerts of two shared sources, so they run alone after the parallel ones, each
/// one starting with the alerts table empty.
/// </summary>
[CollectionDefinition(nameof(AlertsCollection), DisableParallelization = true)]
public sealed class AlertsCollection;
