using System.Collections.Generic;
using Gambetto.Scripts.Community;
using Gambetto.Scripts.GameCore.Room;
using NUnit.Framework;
using UnityEngine;
using MatrixValue = Gambetto.Scripts.GameCore.Room.RoomLayout.MatrixValue;

namespace Gambetto.Tests.Editor
{
    /// <summary>Tests for levels made in the level maker: their rules, file formats and loading.</summary>
    public class LevelDataTests
    {
        [Test]
        public void NewLevelIsValidWithOneStartAndOneExit()
        {
            var level = LevelData.CreateEmpty(6, 5);
            Assert.IsTrue(level.Validate(out var error), error);
            Assert.AreEqual(1, level.Count(LevelData.Start));
            Assert.AreEqual(1, level.Count(LevelData.Exit));
        }

        [Test]
        public void PlacingAStartMovesIt()
        {
            var level = LevelData.CreateEmpty(5, 5);
            level.Set(0, 0, LevelData.Start);
            Assert.AreEqual(1, level.Count(LevelData.Start));
            Assert.AreEqual(LevelData.Start, level.Get(0, 0));
        }

        [Test]
        public void ValidationCatchesMissingPiecesAndLonelyDoors()
        {
            var level = LevelData.CreateEmpty(5, 5);
            level.Set(0, 2, LevelData.Floor); // the exit
            Assert.IsFalse(level.Validate(out _));

            level = LevelData.CreateEmpty(5, 5);
            level.Set(2, 2, LevelData.Door);
            Assert.IsFalse(level.Validate(out _), "a door without a key can never open");
            level.Set(1, 1, LevelData.Key);
            Assert.IsTrue(level.Validate(out var error), error);

            level.cells[0] = "<b>";
            Assert.IsFalse(level.Validate(out _));
        }

        [Test]
        public void CsvHasARingOfPits()
        {
            var csv = LevelData.CreateEmpty(4, 4).ToCsv();
            var lines = csv.TrimEnd('\n').Split('\n');
            Assert.AreEqual(6, lines.Length);
            Assert.AreEqual("X,X,X,X,X,X", lines[0]);
            Assert.AreEqual("X,X,X,X,X,X", lines[5]);
            foreach (var line in lines)
            {
                StringAssert.StartsWith("X,", line);
                StringAssert.EndsWith(",X", line);
            }
        }

        [Test]
        public void RowsRoundTrip()
        {
            var level = LevelData.CreateEmpty(5, 4);
            level.Set(1, 1, "Q2");
            level.Set(2, 3, "PK");
            var copy = LevelData.FromRows(level.ToRows());
            Assert.AreEqual(level.Fingerprint(), copy.Fingerprint());
        }

        [Test]
        public void ResizeKeepsWhatFits()
        {
            var level = LevelData.CreateEmpty(6, 6);
            level.Set(1, 1, "R1");
            level.Resize(4, 8);
            Assert.AreEqual(4, level.width);
            Assert.AreEqual(8, level.height);
            Assert.AreEqual(32, level.cells.Count);
            Assert.AreEqual("R1", level.Get(1, 1));
            level.Resize(1, 100); // clamped
            Assert.AreEqual(LevelData.MinSize, level.width);
            Assert.AreEqual(LevelData.MaxSize, level.height);
        }

        [Test]
        public void TheGameReadsAMadeLevel()
        {
            var level = LevelData.CreateEmpty(5, 5);
            level.Set(2, 1, "Q2");
            level.Set(2, 3, "KN1");
            level.Set(3, 0, LevelData.Bomb);
            var layout = RoomLayout.FromCsv("test", level.ToCsv(), CustomLevelSession.DefaultBehaviours());
            var squares = layout.LoadRoomData();
            Assert.AreEqual(7, squares.GetLength(0));
            Assert.AreEqual(7, squares.GetLength(1));

            var found = new Dictionary<MatrixValue, int>();
            foreach (var square in squares)
            {
                found.TryGetValue(square.Value, out var n);
                found[square.Value] = n + 1;
                if (square.Value == MatrixValue.Queen)
                    Assert.AreEqual(LevelData.Sleeper, square.Identifier);
                if (square.Value == MatrixValue.Knight)
                    Assert.AreEqual(LevelData.Hunter, square.Identifier);
            }
            Assert.AreEqual(1, found[MatrixValue.Spawn]);
            Assert.AreEqual(1, found[MatrixValue.Exit]);
            Assert.AreEqual(1, found[MatrixValue.Queen]);
            Assert.AreEqual(1, found[MatrixValue.Knight]);
            Assert.AreEqual(1, found[MatrixValue.Bomb]);
            Assert.AreEqual(24, found[MatrixValue.Empty]); // the ring of pits around a 5x5 board

            var sleeper = layout.Behaviours.Find(b => b.Id == LevelData.Sleeper);
            Assert.IsFalse(sleeper.Aggressive);
            Assert.AreEqual(LevelData.SleeperWakeDistance, sleeper.ActivationDistanceCells);
            Object.DestroyImmediate(layout);
        }
    }
}
