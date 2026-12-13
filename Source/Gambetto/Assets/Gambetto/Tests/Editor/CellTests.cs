using Gambetto.Scripts.GameCore.Grid;
using Gambetto.Scripts.Utils;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Gambetto.Tests.Editor
{
    public class CellTests
    {
        [Test]
        public void GetNextReturnsTheNeighbourInEachDirection()
        {
            var center = new Cell(Vector2.zero, 0);
            var directions = new[]
            {
                Directions.North, Directions.South, Directions.East, Directions.West,
                Directions.NorthWest, Directions.NorthEast, Directions.SouthEast, Directions.SouthWest
            };
            foreach (var dir in directions)
            {
                var neighbour = new Cell(new Vector2(dir.x, dir.y), 0);
                center.SetNext(dir, neighbour);
                Assert.AreSame(neighbour, center.GetNext(dir), dir.ToString());
            }
        }

        [Test]
        public void GetNextIsNullAtTheEdgeOfTheMap()
        {
            var cell = new Cell(Vector2.zero, 0);
            Assert.IsNull(cell.GetNext(Directions.North));
        }

        [Test]
        public void GetNextRejectsDirectionsThatAreNotASingleStep()
        {
            var cell = new Cell(Vector2.zero, 0);
            cell.SetNext(Directions.SouthWest, new Cell(Vector2.one, 0));

            LogAssert.Expect(LogType.Error, "Cell.GetNext: invalid direction (2, 1)");
            Assert.IsNull(cell.GetNext(new Vector2Int(2, 1)));
        }
    }
}
