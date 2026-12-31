using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Presentation.Content;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests.Backchannel;

public sealed class BackchannelRealContentTests
{
    [Fact]
    public async Task RealContent_TestLabJoinThenStartWorkFromFactionsPage()
    {
        var setup = new ContentLoader().LoadDefault() with { Mode = GameMode.Freeplay };
        using var runtime = new GameRuntime(
            setup,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromHours(1),
                MaxStepsPerIteration = 1,
                MaxBatchSize = 32
            });
        using var session = new GameSession(runtime);
        var token = TestContext.Current.CancellationToken;
        var dispatcher = new ImmediateDispatcher();
        var activity = new ActivityPresenter(session, dispatcher);
        var page = new FactionsPageViewModel(session, activity, dispatcher);
        try
        {
            var channelsLoaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChannelsChanged(object? sender, NotifyCollectionChangedEventArgs args)
            {
                if (page.Channels.Count > 0)
                    channelsLoaded.TrySetResult();
            }

            page.Channels.CollectionChanged += OnChannelsChanged;
            await page.ActivateAsync();
            await channelsLoaded.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            page.Channels.CollectionChanged -= OnChannelsChanged;
            var channel = page.Channels.Single(item =>
                string.Equals(item.Id, "test-lab", StringComparison.OrdinalIgnoreCase));
            page.SelectChannelCommand.Execute(channel);

            Assert.Equal(ChannelState.Invited, channel.State);
            Assert.NotEmpty(channel.Messages);
            Assert.True(channel.CanJoin);
            Assert.Contains(UnlockIds.FactionsManage, session.Current.Unlocks.Unlocked);

            var joined = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void TryCompleteJoined()
            {
                if (channel.State == ChannelState.Member && channel.WorkOptions.Count > 0)
                    joined.TrySetResult();
            }

            void OnChannelChanged(object? sender, PropertyChangedEventArgs args) => TryCompleteJoined();
            void OnWorkOptionsChanged(object? sender, NotifyCollectionChangedEventArgs args) => TryCompleteJoined();

            channel.PropertyChanged += OnChannelChanged;
            channel.WorkOptions.CollectionChanged += OnWorkOptionsChanged;
            await page.JoinChannelCommand.ExecuteAsync(null);
            await joined.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            channel.PropertyChanged -= OnChannelChanged;
            channel.WorkOptions.CollectionChanged -= OnWorkOptionsChanged;
            Assert.NotEmpty(channel.WorkOptions);
            Assert.All(channel.WorkOptions, option => Assert.True(option.IsEnabled));

            var workStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var views = session.Views.Subscribe(view =>
            {
                if (view.Activity?.Target is ActivityTarget.FactionWork { FactionId: "test-lab" })
                    workStarted.TrySetResult();
            });
            await page.ToggleWorkCommand.ExecuteAsync(
                channel.WorkOptions.Single(option => option.Kind == FactionWorkKind.Hacking));
            await workStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            Assert.Equal(
                new ActivityTarget.FactionWork("test-lab", FactionWorkKind.Hacking),
                session.Current.Activity?.Target);
        }
        finally
        {
            page.Dispose();
            activity.Dispose();
        }
    }
}
