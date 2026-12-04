#region

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;

#endregion

namespace Gotrue.Tests.Sessions;

/// <summary>
///     The gate that orders session persistence writes. Unlike <see cref="SemaphoreSlim" /> it must hand over to the
///     next waiter inline, even when the releasing thread has a synchronization context (Unity's), because a Unity
///     WebGL player has no thread pool to resume the waiter on.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SerialGateTests
{
    [TestMethod]
    public void WaitAsync_ShouldCompleteSynchronously_GivenFreeGate()
    {
        var gate = new SerialGate();

        gate.WaitAsync().IsCompleted.Should().BeTrue();
        gate.WaitAsync().IsCompleted.Should().BeFalse();
    }

    [TestMethod]
    public void Release_ShouldResumeTheWaiterInline_GivenCustomSynchronizationContext()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new UnityLikeContext());
        try
        {
            var entered = false;
            var waiter = EnterAsync(gate, () => entered = true);

            gate.Release();

            entered.Should().BeTrue("the waiter must run before Release returns, not on the thread pool");
            waiter.IsCompletedSuccessfully.Should().BeTrue();
            SynchronizationContext.Current.Should().BeOfType<UnityLikeContext>();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [TestMethod]
    public void WaitAsync_ShouldCancelInline_GivenCustomSynchronizationContext()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();
        using var cancellation = new CancellationTokenSource();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new UnityLikeContext());
        try
        {
            var waiter = EnterAsync(gate, () => { }, cancellation.Token);

            cancellation.Cancel();

            waiter.IsCanceled.Should().BeTrue("the cancelled waiter must finish before Cancel returns");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [TestMethod]
    public void Release_ShouldResumeTheWaiterInline_GivenCancellableTokenThatIsNotCancelled()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();
        using var cancellation = new CancellationTokenSource();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new UnityLikeContext());
        try
        {
            var entered = false;
            var waiter = EnterAsync(gate, () => entered = true, cancellation.Token);

            gate.Release();

            entered.Should().BeTrue("a waiter that can be cancelled is still resumed before Release returns");
            waiter.IsCompletedSuccessfully.Should().BeTrue();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [TestMethod]
    public void Release_ShouldServeWaitersInOrder()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();
        var order = new List<int>();
        _ = EnterAsync(gate, () => order.Add(1));
        _ = EnterAsync(gate, () => order.Add(2));
        _ = EnterAsync(gate, () => order.Add(3));

        gate.Release();
        gate.Release();
        gate.Release();

        order.Should().Equal(1, 2, 3);
    }

    [TestMethod]
    public void Release_ShouldSkipCancelledWaiters()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();
        using var cancellation = new CancellationTokenSource();
        var cancelled = EnterAsync(gate, () => { }, cancellation.Token);
        var entered = false;
        _ = EnterAsync(gate, () => entered = true);

        cancellation.Cancel();
        gate.Release();

        cancelled.IsCanceled.Should().BeTrue();
        entered.Should().BeTrue();
    }

    [TestMethod]
    public void Release_ShouldFreeTheGate_GivenNoWaiters()
    {
        var gate = new SerialGate();
        _ = gate.WaitAsync();

        gate.Release();

        gate.WaitAsync().IsCompleted.Should().BeTrue();
    }

    [TestMethod]
    public void Release_ShouldThrow_GivenGateNotHeld()
    {
        var gate = new SerialGate();

        var release = () => gate.Release();

        release.Should().Throw<InvalidOperationException>();
    }

    [TestMethod]
    public async Task WaitAsync_ShouldThrow_GivenCancelledToken()
    {
        var gate = new SerialGate();

        var wait = () => gate.WaitAsync(new CancellationToken(true));

        await wait.Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>Takes the gate the way the SDK does, then runs <paramref name="body" /> (the caller releases).</summary>
    private static async Task EnterAsync(SerialGate gate, Action body, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        body();
    }

    /// <summary>Any context type other than the base one stops .NET inlining continuations, as Unity's does.</summary>
    private sealed class UnityLikeContext : SynchronizationContext
    {
    }
}
