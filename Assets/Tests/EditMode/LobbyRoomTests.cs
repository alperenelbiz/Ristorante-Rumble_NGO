using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Services.Lobbies.Models;

namespace RistoranteRumble.Tests
{
    /// <summary>One lobby, several matches: what each member does next, without the Lobby service.</summary>
    public class LobbyRoomTests
    {
        private const string HOST = "host";
        private const string CLIENT = "client";
        private const float TIMEOUT = 20f;

        private static readonly DateTime START = new(2026, 1, 1);

        private static Lobby Room(int match, string relayCode, params Player[] players) => new(
            hostId: HOST, lastUpdated: START, players: players.ToList(), data: new Dictionary<string, DataObject>
            {
                { LobbyRoom.RELAY_CODE, new DataObject(DataObject.VisibilityOptions.Member, relayCode) },
                { LobbyRoom.MATCH, new DataObject(DataObject.VisibilityOptions.Member, match.ToString()) }
            });

        private static Player Member(string id, int inRoom, int ready) => new(id, data: new Dictionary<string, PlayerDataObject>
        {
            { LobbyRoom.IN_ROOM, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, inRoom.ToString()) },
            { LobbyRoom.READY, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, ready.ToString()) }
        });

        [Test]
        public void NewLobby_NeedsNoMarksAndWaitsForTheHost()
        {
            var lobby = new Lobby(hostId: HOST, players: new List<Player> { new(HOST), new(CLIENT) });

            Assert.That(LobbyRoom.GetMatch(lobby), Is.EqualTo(1));
            Assert.That(lobby.Players.All(p => LobbyRoom.IsInRoom(lobby, p)));
            Assert.That(lobby.Players.Any(p => LobbyRoom.IsReady(lobby, p)), Is.False);
            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, 0), Is.EqualTo(RoomStep.None));
        }

        [Test]
        public void RunningMatch_IsJoinedOnce([Values(1, 2, 3)] int match)
        {
            var lobby = Room(match, "code", Member(HOST, match, match), Member(CLIENT, match, match));

            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, match - 1), Is.EqualTo(RoomStep.JoinMatch));
            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, match), Is.EqualTo(RoomStep.None), "joined the finished match again");
        }

        [Test]
        public void AfterAMatch_OnlyTheHostOpensTheRoom()
        {
            var lobby = Room(1, "code", Member(HOST, 1, 1), Member(CLIENT, 1, 1));
            Assert.That(LobbyRoom.GetNextStep(lobby, HOST, 1), Is.EqualTo(RoomStep.OpenRoom));
            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, 1), Is.EqualTo(RoomStep.None));

            // The old host left, and the service made the client the host
            var left = new Lobby(hostId: CLIENT, players: new List<Player> { Member(CLIENT, 1, 1) }, data: lobby.Data);
            Assert.That(LobbyRoom.GetNextStep(left, CLIENT, 1), Is.EqualTo(RoomStep.OpenRoom));
        }

        [Test]
        public void OpenRoom_ForgetsWhoWasReady_AndWaitsForEveryone()
        {
            var back = Member(HOST, 2, 0);
            var crashed = Member(CLIENT, 1, 1);
            var lobby = Room(2, "", back, crashed);

            Assert.That(LobbyRoom.IsReady(lobby, back), Is.False);
            Assert.That(LobbyRoom.IsReady(lobby, crashed), Is.False, "ready for the last match");
            Assert.That(LobbyRoom.IsInRoom(lobby, crashed), Is.False);
            Assert.That(LobbyRoom.GetNextStep(lobby, HOST, 1), Is.EqualTo(RoomStep.None));
            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, 1), Is.EqualTo(RoomStep.MarkBack));
        }

        [Test]
        public void Ready_CountsOnlyForTheComingMatch([Values(0, 1, 2)] int readyFor)
        {
            var client = Member(CLIENT, 2, readyFor);
            Assert.That(LobbyRoom.IsReady(Room(2, "", client), client), Is.EqualTo(readyFor == 2));
        }

        [Test]
        public void NewcomerInALaterMatch_IsMarkedToo()
        {
            var lobby = Room(3, "", Member(HOST, 3, 0), new Player(CLIENT));
            Assert.That(LobbyRoom.GetNextStep(lobby, CLIENT, 0), Is.EqualTo(RoomStep.MarkBack));
        }

        [Test]
        public void MissingMember_IsFoundAfterTheTimeout_CountedForEachMember()
        {
            var watch = new LobbyWatch();
            var lobby = Room(2, "", Member(HOST, 2, 0), Member(CLIENT, 1, 1));
            Assert.That(watch.FindMissingPlayer(lobby, 0f, TIMEOUT), Is.Null);
            Assert.That(watch.FindMissingPlayer(lobby, TIMEOUT - 1f, TIMEOUT), Is.Null);

            // Someone new, who has not told the others yet
            lobby.Players.Add(new Player("new"));
            Assert.That(watch.FindMissingPlayer(lobby, TIMEOUT, TIMEOUT), Is.EqualTo(CLIENT));
            lobby.Players.RemoveAt(1);
            Assert.That(watch.FindMissingPlayer(lobby, TIMEOUT + 1f, TIMEOUT), Is.Null, "removed a newcomer");
        }

        [Test]
        public void RemovedMemberWhoJoinsAgain_HasTheFullTime()
        {
            var watch = new LobbyWatch();
            var gone = Room(2, "", Member(HOST, 2, 0), Member(CLIENT, 1, 1));
            watch.FindMissingPlayer(gone, 0f, TIMEOUT);
            Assert.That(watch.FindMissingPlayer(gone, TIMEOUT, TIMEOUT), Is.EqualTo(CLIENT));
            watch.FindMissingPlayer(Room(2, "", Member(HOST, 2, 0)), TIMEOUT + 1f, TIMEOUT);

            var again = Room(2, "", Member(HOST, 2, 0), new Player(CLIENT));
            Assert.That(watch.FindMissingPlayer(again, 80f, TIMEOUT), Is.Null, "removed at once");
            Assert.That(watch.FindMissingPlayer(again, 79f + TIMEOUT, TIMEOUT), Is.Null);
            Assert.That(watch.FindMissingPlayer(again, 80f + TIMEOUT, TIMEOUT), Is.EqualTo(CLIENT));
        }

        [Test]
        public void MemberWhoCameBack_StartsAgainAfterTheNextMatch()
        {
            var watch = new LobbyWatch();
            watch.FindMissingPlayer(Room(2, "", Member(CLIENT, 1, 1)), 0f, TIMEOUT);
            watch.FindMissingPlayer(Room(2, "", Member(CLIENT, 2, 0)), 1f, TIMEOUT);
            Assert.That(watch.FindMissingPlayer(Room(3, "", Member(CLIENT, 2, 2)), 500f, TIMEOUT), Is.Null);
        }

        [Test]
        public void Host_IsSilentOnlyWithoutASignOfLife()
        {
            var watch = new LobbyWatch();
            Lobby At(string host, int second) => new(hostId: host, lastUpdated: START.AddSeconds(second));

            Assert.That(watch.IsHostSilent(At(HOST, 0), 100f, TIMEOUT), Is.False, "the first look");
            Assert.That(watch.IsHostSilent(At(HOST, 0), 119f, TIMEOUT), Is.False);
            Assert.That(watch.IsHostSilent(At(HOST, 15), 120f, TIMEOUT), Is.False, "a heartbeat came");
            Assert.That(watch.IsHostSilent(At(HOST, 15), 140f, TIMEOUT), Is.True);
            Assert.That(watch.IsHostSilent(At(CLIENT, 15), 140f, TIMEOUT), Is.False, "a new host has the full time");

            watch.Reset();
            Assert.That(watch.IsHostSilent(At(CLIENT, 15), 500f, TIMEOUT), Is.False, "after a match");
            Assert.That(watch.IsHostSilent(At(CLIENT, 15), 500f + TIMEOUT, TIMEOUT), Is.True, "heartbeats of the last room still count");
        }

        [Test]
        public void HostWithoutAHeartbeatSoFar_IsNotSilent()
        {
            var watch = new LobbyWatch();
            Lobby At(int second, int version) => new(hostId: HOST, lastUpdated: START.AddSeconds(second), version: version);

            Assert.That(watch.IsHostSilent(At(0, 1), 0f, TIMEOUT), Is.False);
            Assert.That(watch.IsHostSilent(At(0, 1), 500f, TIMEOUT), Is.False, "nothing seen yet");
            Assert.That(watch.IsHostSilent(At(501, 2), 501f, TIMEOUT), Is.False, "someone pressed ready");
            Assert.That(watch.IsHostSilent(At(501, 2), 900f, TIMEOUT), Is.False, "ready is not a heartbeat");

            Assert.That(watch.IsHostSilent(At(901, 2), 901f, TIMEOUT), Is.False, "the first heartbeat");
            Assert.That(watch.IsHostSilent(At(901, 2), 901f + TIMEOUT, TIMEOUT), Is.True);
        }

        [Test]
        public void OvertakenAnswer_IsOutdated_ButAHeartbeatIsNot()
        {
            var current = new Lobby(version: 5, lastUpdated: START);
            Assert.That(LobbyRoom.IsOutdated(new Lobby(version: 4, lastUpdated: START), current));
            Assert.That(LobbyRoom.IsOutdated(new Lobby(version: 5, lastUpdated: START.AddSeconds(15)), current), Is.False);
            Assert.That(LobbyRoom.IsOutdated(new Lobby(version: 6, lastUpdated: START), current), Is.False);
        }

        [Test]
        public void Version_DiffersWithTheBuildAndThePacketSize()
        {
            string mine = LobbyRoom.DescribeVersion("0.1.42", 1200);
            var lobby = new Lobby(data: new Dictionary<string, DataObject>
            {
                { LobbyRoom.VERSION, new DataObject(DataObject.VisibilityOptions.Member, mine) }
            });

            Assert.That(LobbyRoom.HasVersion(lobby, mine));
            Assert.That(LobbyRoom.HasVersion(lobby, LobbyRoom.DescribeVersion("0.1.43", 1200)), Is.False);
            Assert.That(LobbyRoom.HasVersion(lobby, LobbyRoom.DescribeVersion("0.1.42", 1400)), Is.False);
            Assert.That(LobbyRoom.HasVersion(Room(1, ""), mine), Is.False, "a build that did not write it yet");
        }

        [Test]
        public void Tries_EndByNumberAndByTime()
        {
            var settings = UnityEngine.ScriptableObject.CreateInstance<LobbySettingsSO>();
            settings.connectionTries = 3;
            settings.connectionTimeLimit = 35f;
            Assert.That(settings.AllowsTry(3, 34f));
            Assert.That(settings.AllowsTry(4, 0f), Is.False);
            Assert.That(settings.AllowsTry(2, 35f), Is.False);
            UnityEngine.Object.DestroyImmediate(settings);
        }

        [Test]
        public void Settings_LeaveTimeForMissedHeartbeats()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<LobbySettingsSO>("Assets/Data/Settings/LobbySettings.asset");
            Assert.That(settings.hostSilenceTimeout, Is.GreaterThan(2f * settings.heartbeatInterval));
        }
    }
}
