using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game28.Core;
using Game28.Game;
using Game28.Game.Net;
using NUnit.Framework;
using UnityEngine;

namespace Game28.Tests
{
    public class CompactJsonTests
    {
        sealed class Recorder : ITableListener
        {
            public readonly List<TableEvent> Events = new List<TableEvent>();
            readonly Func<TableSession> host;
            public Recorder(Func<TableSession> host) { this.host = host; }
            public bool Idle => true;
            public Action<PlayerAction> Send;
            public void OnEvent(TableEvent e)
            {
                Events.Add(e.Clone());
                var legal = e.cards == null ? null : CardCode.To(e.cards);
                if (e.type == Ev.TurnStart && e.seat == 0 && e.controlled && legal != null && legal.Count > 0) Send(PlayerAction.Play(legal[0]));
                if (e.type == Ev.BidTurn && e.seat == 0 && e.controlled) Send(e.canPass ? PlayerAction.Simple(Act.Pass) : PlayerAction.Bid(e.minimumBid)); // the first bidder cannot pass, and nothing plays for a person who does not answer
                if (e.type == Ev.TrumpChoice && e.seat == 0 && e.controlled) Send(PlayerAction.Trump(CardCode.To(e.cards)[0]));
                if (e.type == Ev.RoundEnd || e.type == Ev.ReadyState) Send(PlayerAction.Simple(Act.Ready));
            }
        }

        static IEnumerator NoWait(float s) { yield break; }

        static List<TableEvent> RecordEvents(int rounds)
        {
            TableSession session = null;
            var kinds = new[] { TableSession.SeatKind.Human, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot, TableSession.SeatKind.Bot };
            session = new TableSession(kinds, new[] { "You", "Lena", "Asha", "Marco" }, () => RuleSet.Standard(), 5) { Wait = NoWait };
            var rec = new Recorder(() => session);
            rec.Send = a => session.Submit(0, a);
            session.AddListener(0, rec);
            var stack = new Stack<IEnumerator>();
            stack.Push(session.Run());
            for (int i = 0; i < 3_000_000 && rec.Events.Count(e => e.type == Ev.RoundEnd) < rounds; i++)
            {
                var top = stack.Peek();
                if (top.MoveNext()) { if (top.Current is IEnumerator inner) stack.Push(inner); }
                else { stack.Pop(); if (stack.Count == 0) break; }
            }
            return rec.Events;
        }

        [Test]
        public void EveryKindOfEventSurvivesTheShortTextUnchangedAndIsMuchSmaller()
        {
            var events = RecordEvents(6);
            Assert.Greater(events.Count, 300);
            Assert.Greater(events.Select(e => e.type).Distinct().Count(), 10, "most kinds of event were seen");
            long full = 0, shortLen = 0;
            foreach (var e in events)
            {
                var m = new NetMessage { kind = MsgKind.Event, ev = e };
                string fullJson = JsonUtility.ToJson(m);
                string compact = m.ToJson();
                full += fullJson.Length;
                shortLen += compact.Length;
                var back = NetMessage.FromJson(compact);
                Assert.IsNotNull(back);
                Assert.AreEqual(fullJson, JsonUtility.ToJson(back), "an event of kind " + e.type + " changed on the way");
            }
            System.IO.File.WriteAllText("Temp/g28-compact-size.txt", "full " + full / events.Count + " B, short " + shortLen / events.Count + " B over " + events.Count + " events");
            UnityEngine.Debug.Log("[test] event text: full " + full / events.Count + " B, short " + shortLen / events.Count + " B on average over " + events.Count + " events");
            Assert.Less(shortLen * 2, full, "the short text is less than half the size");
        }

        [Test]
        public void ActionsAndPlainMessagesSurviveToo()
        {
            var list = new List<NetMessage>
            {
                new NetMessage { kind = MsgKind.Hello, deviceId = "dev-1", name = "Asha \"A\"", avatar = 3 },
                new NetMessage { kind = MsgKind.Lobby, names = new[] { "A", "B" }, seats = new[] { 0, 2 }, faces = new[] { 1, 4 }, seat = 1 },
                new NetMessage { kind = MsgKind.Start, seat = 2, names = new[] { "A", "B", "C", "D" }, faces = new[] { 0, -1, 2, -1 }, rejoin = true },
                new NetMessage { kind = MsgKind.Action, act = PlayerAction.Bid(15) },
                new NetMessage { kind = MsgKind.Action, act = PlayerAction.Simple(Act.Ready) },
                new NetMessage { kind = MsgKind.Action, act = PlayerAction.Play(new Card(Suit.Hearts, Rank.Jack)) },
                new NetMessage { kind = MsgKind.Chat, chat = 4, seat = 1 },
                new NetMessage { kind = MsgKind.Bye, text = "The host left the game." },
                new NetMessage { kind = MsgKind.Refused, text = "The table is full." },
            };
            foreach (var m in list)
            {
                string compact = m.ToJson();
                var back = NetMessage.FromJson(compact);
                Assert.IsNotNull(back, compact);
                Assert.AreEqual(m.kind, back.kind);
                Assert.AreEqual(NetMessage.ProtocolVersion, back.version, "the version always travels: " + compact);
                Assert.AreEqual(JsonUtility.ToJson(new NetMessage { kind = m.kind, version = m.version, deviceId = m.deviceId, name = m.name, text = m.text, avatar = m.avatar, seat = m.seat, names = m.names, seats = m.seats, faces = m.faces, chat = m.chat, rejoin = m.rejoin, ev = null, act = m.kind == MsgKind.Action ? m.act : null }),
                    JsonUtility.ToJson(new NetMessage { kind = back.kind, version = back.version, deviceId = back.deviceId, name = back.name, text = back.text, avatar = back.avatar, seat = back.seat, names = back.names, seats = back.seats, faces = back.faces, chat = back.chat, rejoin = back.rejoin, ev = null, act = m.kind == MsgKind.Action ? back.act : null }), compact);
            }
            Assert.Less(new NetMessage { kind = MsgKind.Action, act = PlayerAction.Simple(Act.Ready) }.ToJson().Length, 80);
        }

        [Test]
        public void ATextFromTheOldFullFormatStillReads()
        {
            var m = new NetMessage { kind = MsgKind.Event, ev = new TableEvent { type = Ev.CardPlayed, seat = 2, card = 17 } };
            var back = NetMessage.FromJson(JsonUtility.ToJson(m));
            Assert.AreEqual(17, back.ev.card);
            Assert.AreEqual(2, back.ev.seat);
        }
    }
}
