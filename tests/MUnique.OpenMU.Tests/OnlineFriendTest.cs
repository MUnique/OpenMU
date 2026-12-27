// <copyright file="OnlineFriendTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Moq;
using MUnique.OpenMU.FriendServer;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests the subscriptions of the <see cref="OnlineFriend"/>, when friends leave the game at the same time.
/// </summary>
[TestFixture]
public class OnlineFriendTest
{
    private static readonly IFriendNotifier Notifier = Mock.Of<IFriendNotifier>();

    /// <summary>
    /// Tests that two friends can leave at the same time, and that no subscriptions remain.
    /// </summary>
    [Test]
    public void FriendsCanLeaveAtTheSameTime()
    {
        const int attempts = 20000;
        var pairs = Enumerable.Range(0, attempts).Select(_ => (First: CreateFriend("first"), Second: CreateFriend("second"))).ToList();
        foreach (var (first, second) in pairs)
        {
            first.AddSubscription(second.Subscribe(first));
            second.AddSubscription(first.Subscribe(second));
        }

        var exceptions = new List<Exception>();
        using var barrier = new Barrier(2);
        var leaveFirst = new Thread(() => LeaveAll(pairs.Select(pair => pair.First)));
        leaveFirst.Start();
        LeaveAll(pairs.Select(pair => pair.Second));
        leaveFirst.Join();

        Assert.That(exceptions, Is.Empty);
        Assert.That(pairs.Count(pair => pair.First.Subscribers.Count + pair.Second.Subscribers.Count > 0), Is.Zero);

        void LeaveAll(IEnumerable<OnlineFriend> friends)
        {
            foreach (var friend in friends)
            {
                barrier.SignalAndWait();
                try
                {
                    friend.OnCompleted();
                }
                catch (Exception ex)
                {
                    lock (exceptions)
                    {
                        exceptions.Add(ex);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Tests that a player can enter the game, while a friend, who was found in the list of online friends, just left it.
    /// </summary>
    [Test]
    public void FriendWhoLeftCanBeSubscribed()
    {
        var player = CreateFriend("player");
        var friend = CreateFriend("friend");
        friend.OnCompleted();

        player.AddSubscription(friend.Subscribe(player));
        Assert.That(friend.HasSubscriber(player), Is.True);

        player.OnCompleted();
        Assert.That(friend.Subscribers, Is.Empty);
    }

    /// <summary>
    /// Tests that a player who already left the game doesn't stay a subscriber, because nobody would remove it anymore.
    /// </summary>
    [Test]
    public void PlayerWhoLeftDoesNotStaySubscriber()
    {
        var player = CreateFriend("player");
        var friend = CreateFriend("friend");
        player.OnCompleted();

        player.AddSubscription(friend.Subscribe(player));

        Assert.That(friend.Subscribers, Is.Empty);
    }

    private static OnlineFriend CreateFriend(string name) => new(Notifier, name);
}
