using System;
using System.Collections.Generic;
using Gambetto.Scripts.Utils;
using UnityEngine;

namespace Gambetto.Scripts.GameCore.Room
{
    [CreateAssetMenu(fileName = "RoomLayout", menuName = "ScriptableObjects/RoomLayout")]
    public class RoomLayout : ScriptableObject
    {
        [SerializeField]
        public string topologyDescription;

        [SerializeField]
        private TextAsset roomCsvTextAsset;

        [SerializeField]
        private Vector2Int exitSide = Directions.North;

        private Square[,] _roomSquares;

        public Square[,] Squares => _roomSquares;

        [SerializeField]
        private List<Behaviour> behaviours;

        public List<Behaviour> Behaviours => behaviours;

        /// <summary>
        /// Makes a room from CSV text instead of a CSV asset: used for levels made in the level
        /// maker and downloaded from the community server.
        /// </summary>
        public static RoomLayout FromCsv(string roomName, string csv, List<Behaviour> roomBehaviours)
        {
            var layout = CreateInstance<RoomLayout>();
            layout.name = roomName;
            layout.roomCsvTextAsset = new TextAsset(csv) { name = roomName };
            layout.behaviours = roomBehaviours ?? new List<Behaviour>();
            return layout;
        }

        public Vector2Int GetExit()
        {
            return exitSide;
        }

        public int GetSizeRow()
        {
            return _roomSquares.GetLength(0);
        }

        public int GetSizeColumn()
        {
            return _roomSquares.GetLength(1);
        }

        /// <summary>
        /// Loads the room data from the CSV file. And loads the default behaviours for the pieces.
        /// </summary>
        /// <returns>The created square matrix</returns>
        public Square[,] LoadRoomData()
        {
            _roomSquares = ParseCSV();
            // Load default behaviours
            return _roomSquares;
        }

        private Square[,] ParseCSV()
        {
            if (roomCsvTextAsset == null)
                throw new InvalidOperationException($"Room layout '{name}' has no CSV assigned");

            // Split the CSV into lines, ignoring blank ones (e.g. a trailing newline at the end of the file)
            var lines = new List<string>();
            foreach (
                var line in roomCsvTextAsset
                    .text
                    .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
            )
            {
                if (line.Trim().Length > 0)
                    lines.Add(line);
            }

            int rows = lines.Count;
            if (rows == 0)
                throw new ArgumentException($"Room CSV '{roomCsvTextAsset.name}' is empty");
            int cols = lines[0].Split(',').Length;

            Square[,] matrix = new Square[rows, cols];

            for (int i = rows - 1; i >= 0; i--)
            {
                string[] cells = lines[rows - 1 - i].Split(',');
                if (cells.Length != cols)
                    throw new ArgumentException(
                        $"Room CSV '{roomCsvTextAsset.name}': row {rows - i} has {cells.Length} cells, expected {cols} (every row must have the same number of cells)"
                    );

                for (int j = cells.Length - 1; j >= 0; j--)
                {
                    matrix[i, j] = ParseCellValue(cells[cells.Length - 1 - j].Trim());
                }
            }
            return matrix;
        }

        private Square ParseCellValue(string cellValue)
        {
            var identifier = 0; // Default value if no number is found
            cellValue = cellValue.Replace(" ", ""); // Remove spaces
            cellValue = cellValue.ToUpper(); //transform the cellvalue to uppercase
            if (cellValue.Length == 0)
                return new Square(MatrixValue.Floor, identifier);

            foreach (var mapping in CellValueMappings)
            {
                if (!cellValue.StartsWith(mapping.Key, StringComparison.Ordinal))
                    continue;

                // If there's more content after the symbol, try to parse it as a number
                if (cellValue.Length > mapping.Key.Length)
                {
                    string numberPart = cellValue.Substring(mapping.Key.Length);
                    int.TryParse(numberPart, out identifier);
                }
                return new Square(mapping.Value, identifier);
            }
            throw new ArgumentException("Invalid cell value: " + cellValue);
        }

        public class Square
        {
            public Square(MatrixValue value, int identifier)
            {
                Value = value;
                Identifier = identifier;
            }

            public MatrixValue Value { get; set; }
            public int Identifier { get; set; }
            public List<Vector2Int> DefaultBehaviour { get; set; }
        }

        public enum MatrixValue
        {
            Empty, // x
            Bomb,
            Key, // key
            Door, // door
            Floor, // cell with no value
            Spawn, // s
            Exit, // e
            Pawn, // ♟ p P
            Rook, // ♖ r R
            Bishop, // ♗ b B
            Knight, // ♘ kn KN
            Queen, // ♛ q Q
            King, // ♚ k K
            PK, // pk
            PB, // pb
            PR, // pt
            PP // pp
        }

        // Matched by prefix, in this order: longer symbols that share a prefix with a shorter one
        // (PK before P, KN before K, ...) must come first. A list keeps that order guaranteed.
        private static readonly List<KeyValuePair<string, MatrixValue>> CellValueMappings =
            new()
            {
                new("BOMB", MatrixValue.Bomb),
                new("PK", MatrixValue.PK),
                new("PB", MatrixValue.PB),
                new("PR", MatrixValue.PR),
                new("PP", MatrixValue.PP),
                new("X", MatrixValue.Empty),
                new("S", MatrixValue.Spawn),
                new("E", MatrixValue.Exit),
                new("♟", MatrixValue.Pawn),
                new("P", MatrixValue.Pawn),
                new("♖", MatrixValue.Rook),
                new("R", MatrixValue.Rook),
                new("♘", MatrixValue.Knight),
                new("KN", MatrixValue.Knight),
                new("♗", MatrixValue.Bishop),
                new("B", MatrixValue.Bishop),
                new("♛", MatrixValue.Queen),
                new("Q", MatrixValue.Queen),
                new("♚", MatrixValue.King),
                new("K", MatrixValue.King),
                new("DOOR", MatrixValue.Door),
                new("UNLOCK", MatrixValue.Key)
            };
    }
}
