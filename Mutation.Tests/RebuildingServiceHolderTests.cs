using CognitiveSupport;

namespace Mutation.Tests;

// Issue #475: a settings save rebuilds a provider service only when what it is built from
// changed, and a rebuild that throws must leave the working service in place.
public class RebuildingServiceHolderTests
{
	[Fact]
	public void Constructor_BuildsOnce_AndCurrentIsThatInstance()
	{
		var source = new Source("a");

		var holder = source.CreateHolder();

		Assert.Equal(1, source.BuildCount);
		Assert.Equal(1, holder.Current.Generation);
	}

	[Fact]
	public void Refresh_UnchangedFingerprint_KeepsTheSameInstance()
	{
		var source = new Source("a");
		var holder = source.CreateHolder();
		var before = holder.Current;

		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Unchanged, outcome);
		Assert.Same(before, holder.Current);
		Assert.Equal(1, source.BuildCount);
	}

	[Fact]
	public void Refresh_ChangedFingerprint_BuildsANewInstance()
	{
		var source = new Source("a");
		var holder = source.CreateHolder();
		var before = holder.Current;

		source.Fingerprint = "b";
		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Rebuilt, outcome);
		Assert.NotSame(before, holder.Current);
		Assert.Equal(2, holder.Current.Generation);
	}

	[Fact]
	public void Refresh_AfterARebuild_DoesNotRebuildAgainForTheSameSettings()
	{
		var source = new Source("a");
		var holder = source.CreateHolder();
		source.Fingerprint = "b";
		holder.Refresh();

		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Unchanged, outcome);
		Assert.Equal(2, source.BuildCount);
	}

	[Fact]
	public void Refresh_BuildThrows_KeepsTheOldInstance_AndReportsTheFailure()
	{
		var source = new Source("a");
		var holder = source.CreateHolder();
		var before = holder.Current;

		source.Fingerprint = "b";
		source.FailNextBuild = new InvalidOperationException("bad endpoint");
		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Failed, outcome);
		Assert.Same(before, holder.Current);
		var reported = Assert.Single(source.Failures);
		Assert.Equal("bad endpoint", reported.Message);
	}

	[Fact]
	public void Refresh_AfterAFailure_TriesAgainOnTheNextSave()
	{
		// The fingerprint must not advance on a failure, or the service would stay on the
		// old settings for good with no further attempt.
		var source = new Source("a");
		var holder = source.CreateHolder();
		source.Fingerprint = "b";
		source.FailNextBuild = new InvalidOperationException("bad endpoint");
		holder.Refresh();

		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Rebuilt, outcome);
		Assert.Equal(3, holder.Current.Generation);
	}

	[Fact]
	public void Refresh_BuildReturnsNull_CountsAsAFailure()
	{
		var source = new Source("a");
		var holder = source.CreateHolder();
		var before = holder.Current;

		source.Fingerprint = "b";
		source.ReturnNullNextBuild = true;
		var outcome = holder.Refresh();

		Assert.Equal(ServiceRefreshOutcome.Failed, outcome);
		Assert.Same(before, holder.Current);
		Assert.Single(source.Failures);
	}

	[Fact]
	public void Constructor_FirstBuildThrows_Propagates()
	{
		// There is no old service to fall back on at startup.
		var source = new Source("a") { FailNextBuild = new InvalidOperationException("startup") };

		var ex = Assert.Throws<InvalidOperationException>(() => source.CreateHolder());

		Assert.Equal("startup", ex.Message);
		Assert.Empty(source.Failures);
	}

	private sealed record Built(int Generation);

	private sealed class Source
	{
		public Source(string fingerprint) => Fingerprint = fingerprint;

		public string Fingerprint { get; set; }
		public int BuildCount { get; private set; }
		public Exception? FailNextBuild { get; set; }
		public bool ReturnNullNextBuild { get; set; }
		public List<Exception> Failures { get; } = new();

		public RebuildingServiceHolder<Built> CreateHolder() =>
			new(() => Fingerprint, Build, Failures.Add);

		private Built Build()
		{
			BuildCount++;
			if (FailNextBuild is { } failure)
			{
				FailNextBuild = null;
				throw failure;
			}
			if (ReturnNullNextBuild)
			{
				ReturnNullNextBuild = false;
				return null!;
			}
			return new Built(BuildCount);
		}
	}
}
