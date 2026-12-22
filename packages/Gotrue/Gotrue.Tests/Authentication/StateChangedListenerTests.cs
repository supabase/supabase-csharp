#region

using System.Collections.Generic;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using static Supabase.Gotrue.Constants;
using static Supabase.Gotrue.Constants.AuthState;

#endregion

namespace Gotrue.Tests.Authentication;

[TestClass]
[TestCategory("Unit")]
public class StateChangedListenerTests
{
    private readonly IGotrueClient<User, Session> client = new Client(new ClientOptions { AutoRefreshToken = false });
    private readonly List<AuthState> stateChanges = new();

    [TestMethod]
    public void NotifyAuthStateChange_ShouldNotifyTheOtherListeners_GivenAListenerThatRemovesItself()
    {
        this.client.AddStateChangedListener(Once);
        this.client.AddStateChangedListener(this.Record);
        this.client.NotifyAuthStateChange(SignedIn);
        this.client.NotifyAuthStateChange(SignedOut);
        this.stateChanges.Should().Equal(SignedIn, SignedIn, SignedOut);

        void Once(IGotrueClient<User, Session> sender, AuthState state)
        {
            this.Record(sender, state);
            sender.RemoveStateChangedListener(Once);
        }
    }

    [TestMethod]
    public void NotifyAuthStateChange_ShouldNotifyTheNewListenerOnce_GivenAListenerThatAddsIt()
    {
        this.client.AddStateChangedListener((sender, _) => sender.AddStateChangedListener(this.Record));
        this.client.NotifyAuthStateChange(SignedIn);
        this.client.NotifyAuthStateChange(TokenRefreshed);
        this.client.NotifyAuthStateChange(SignedOut);
        this.stateChanges.Should().Equal(TokenRefreshed, SignedOut);
    }

    [TestMethod]
    public void NotifyAuthStateChange_ShouldNotNotify_GivenListenersWereCleared()
    {
        this.client.AddStateChangedListener(this.Record);
        this.client.ClearStateChangedListeners();
        this.client.NotifyAuthStateChange(SignedIn);
        this.stateChanges.Should().BeEmpty();
    }

    private void Record(IGotrueClient<User, Session> sender, AuthState state) => this.stateChanges.Add(state);
}
