using System;
using System.Reflection;
using Gambetto.Scripts.GameCore.Room;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using MatrixValue = Gambetto.Scripts.GameCore.Room.RoomLayout.MatrixValue;

namespace Gambetto.Tests.Editor
{
    /// <summary>
    /// Tests for the CSV reader that turns a room file into a grid of squares
    /// (see Docs/guideCSV.md for the format).
    /// </summary>
    public class RoomLayoutTests
    {
        private static RoomLayout LayoutFromCsv(string csv)
        {
            var layout = ScriptableObject.CreateInstance<RoomLayout>();
            var textAsset = new TextAsset(csv) { name = "test room" };
            typeof(RoomLayout)
                .GetField("roomCsvTextAsset", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(layout, textAsset);
            return layout;
        }

        // The reader stores rows bottom-up and columns right-to-left, so the first cell of the
        // file ends up in the last row and last column.
        private static RoomLayout.Square FromFile(RoomLayout.Square[,] squares, int fileRow, int fileColumn)
        {
            return squares[
                squares.GetLength(0) - 1 - fileRow,
                squares.GetLength(1) - 1 - fileColumn
            ];
        }

        [Test]
        public void ParsesSymbolsAndIdentifiers()
        {
            var squares = LayoutFromCsv("s,,x\np2,kn,k\nbomb,door,e").LoadRoomData();

            Assert.AreEqual(3, squares.GetLength(0));
            Assert.AreEqual(3, squares.GetLength(1));
            Assert.AreEqual(MatrixValue.Spawn, FromFile(squares, 0, 0).Value);
            Assert.AreEqual(MatrixValue.Floor, FromFile(squares, 0, 1).Value);
            Assert.AreEqual(MatrixValue.Empty, FromFile(squares, 0, 2).Value);
            Assert.AreEqual(MatrixValue.Pawn, FromFile(squares, 1, 0).Value);
            Assert.AreEqual(2, FromFile(squares, 1, 0).Identifier);
            Assert.AreEqual(MatrixValue.Bomb, FromFile(squares, 2, 0).Value);
            Assert.AreEqual(MatrixValue.Door, FromFile(squares, 2, 1).Value);
            Assert.AreEqual(MatrixValue.Exit, FromFile(squares, 2, 2).Value);
        }

        [Test]
        public void LongerSymbolsWinOverTheirShorterPrefix()
        {
            var squares = LayoutFromCsv("kn,k,pk,p").LoadRoomData();

            Assert.AreEqual(MatrixValue.Knight, FromFile(squares, 0, 0).Value);
            Assert.AreEqual(MatrixValue.King, FromFile(squares, 0, 1).Value);
            Assert.AreEqual(MatrixValue.PK, FromFile(squares, 0, 2).Value);
            Assert.AreEqual(MatrixValue.Pawn, FromFile(squares, 0, 3).Value);
        }

        [Test]
        public void IgnoresBlankLinesAndATrailingNewline()
        {
            var squares = LayoutFromCsv("s,e\r\n\r\nx,x\r\n\r\n").LoadRoomData();

            Assert.AreEqual(2, squares.GetLength(0));
            Assert.AreEqual(2, squares.GetLength(1));
        }

        [Test]
        public void RejectsRowsWithTheWrongNumberOfCells()
        {
            var layout = LayoutFromCsv("s,,e\nx,x");

            var error = Assert.Throws<ArgumentException>(() => layout.LoadRoomData());
            StringAssert.Contains("row 2", error.Message);
        }

        [Test]
        public void RejectsUnknownSymbols()
        {
            Assert.Throws<ArgumentException>(() => LayoutFromCsv("s,zz").LoadRoomData());
        }

        [Test]
        public void EveryRoomInTheProjectLoads()
        {
            var guids = AssetDatabase.FindAssets("t:RoomLayout");
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var layout = AssetDatabase.LoadAssetAtPath<RoomLayout>(path);
                Assert.DoesNotThrow(() => layout.LoadRoomData(), path);
            }
        }
    }
}
