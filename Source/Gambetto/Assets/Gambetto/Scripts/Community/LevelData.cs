using System;
using System.Collections.Generic;
using System.Text;

namespace Gambetto.Scripts.Community
{
    /// <summary>
    /// A level made in the level maker: a single room, stored as a grid of cell symbols (the same
    /// symbols the game's level CSV files use, see Docs/guideCSV.md). The grid doesn't include the
    /// outer ring of pits every room needs: <see cref="ToCsv"/> adds it.
    /// </summary>
    [Serializable]
    public class LevelData
    {
        public const int MinSize = 4;
        public const int MaxSize = 16;
        public const int MaxNameLength = 40;
        public const int MaxAuthorLength = 24;

        // Cell symbols
        public const string Floor = "";
        public const string Pit = "X";
        public const string Start = "S";
        public const string Exit = "E";
        public const string Key = "UNLOCK";
        public const string Door = "DOOR";
        public const string Bomb = "BOMB";

        // Enemy behaviour ids, written right after the enemy symbol (e.g. "Q2")
        public const int Hunter = 1; // chases you from the first move
        public const int Sleeper = 2; // waits until you come close
        public const int SleeperWakeDistance = 3;

        private static readonly string[] EnemySymbols = { "P", "R", "B", "KN", "Q" };
        private static readonly string[] PowerUpSymbols = { "PK", "PB", "PR", "PP" };

        public string name = "";
        public string author = "";
        public string code = ""; // server code, once published or when downloaded
        public int width;
        public int height;
        public List<string> cells = new(); // row-major, top row first

        public static LevelData CreateEmpty(int width = 9, int height = 9)
        {
            var level = new LevelData { width = width, height = height };
            for (var i = 0; i < width * height; i++)
                level.cells.Add(Floor);
            level.Set(height - 1, width / 2, Start);
            level.Set(0, width / 2, Exit);
            return level;
        }

        public string Get(int row, int column) => cells[row * width + column];

        public void Set(int row, int column, string symbol)
        {
            // there is only one start, one exit and one key: placing one moves it
            if (symbol == Start || symbol == Exit || symbol == Key)
                for (var i = 0; i < cells.Count; i++)
                    if (cells[i] == symbol)
                        cells[i] = Floor;
            cells[row * width + column] = symbol;
        }

        public bool InBounds(int row, int column) =>
            row >= 0 && row < height && column >= 0 && column < width;

        public int Count(string symbol)
        {
            var n = 0;
            foreach (var c in cells)
                if (c == symbol)
                    n++;
            return n;
        }

        /// <summary>Grows or shrinks the grid, keeping what fits (anchored at the top-left).</summary>
        public void Resize(int newWidth, int newHeight)
        {
            newWidth = Math.Clamp(newWidth, MinSize, MaxSize);
            newHeight = Math.Clamp(newHeight, MinSize, MaxSize);
            var resized = new List<string>(newWidth * newHeight);
            for (var r = 0; r < newHeight; r++)
            for (var c = 0; c < newWidth; c++)
                resized.Add(r < height && c < width ? Get(r, c) : Floor);
            width = newWidth;
            height = newHeight;
            cells = resized;
        }

        public LevelData Clone()
        {
            return new LevelData
            {
                name = name,
                author = author,
                code = code,
                width = width,
                height = height,
                cells = new List<string>(cells)
            };
        }

        /// <summary>Identifies the layout: changes whenever a cell or the size changes.</summary>
        public string Fingerprint() => width + "x" + height + ":" + string.Join(",", cells);

        public static bool IsEnemy(string symbol) => Array.IndexOf(EnemySymbols, EnemyKind(symbol)) >= 0;

        public static bool IsPowerUp(string symbol) => Array.IndexOf(PowerUpSymbols, symbol) >= 0;

        /// <summary>The enemy symbol without its behaviour id: "Q2" -> "Q".</summary>
        public static string EnemyKind(string symbol) => (symbol ?? "").TrimEnd('1', '2');

        public static bool IsSleeper(string symbol) =>
            IsEnemy(symbol) && symbol.EndsWith(Sleeper.ToString(), StringComparison.Ordinal);

        public static bool IsKnownSymbol(string symbol)
        {
            switch (symbol)
            {
                case Floor:
                case Pit:
                case Start:
                case Exit:
                case Key:
                case Door:
                case Bomb:
                    return true;
            }
            if (IsPowerUp(symbol))
                return true;
            var kind = EnemyKind(symbol);
            return Array.IndexOf(EnemySymbols, kind) >= 0
                && (symbol == kind || symbol == kind + Hunter || symbol == kind + Sleeper);
        }

        /// <summary>Checks what the game needs to load the level. Same rules as the server.</summary>
        public bool Validate(out string error)
        {
            error = null;
            if (width < MinSize || width > MaxSize || height < MinSize || height > MaxSize)
                error = $"The board must be between {MinSize} and {MaxSize} squares per side.";
            else if (cells.Count != width * height)
                error = "The board is damaged: its size doesn't match its squares.";
            else if (cells.Exists(c => !IsKnownSymbol(c)))
                error = "The board has a square the game doesn't know.";
            else if (Count(Start) != 1)
                error = "Place your start square.";
            else if (Count(Exit) != 1)
                error = "Place the exit.";
            else if (Count(Key) > 1)
                error = "A level can have only one key.";
            else if (Count(Door) > 0 && Count(Key) == 0)
                error = "Doors open with a key: add one, or remove the doors.";
            return error == null;
        }

        /// <summary>The level as a room CSV, with the ring of pits around it.</summary>
        public string ToCsv()
        {
            var sb = new StringBuilder();
            var border = string.Join(",", Repeat(Pit, width + 2));
            sb.Append(border).Append('\n');
            for (var r = 0; r < height; r++)
            {
                sb.Append(Pit);
                for (var c = 0; c < width; c++)
                    sb.Append(',').Append(Get(r, c));
                sb.Append(',').Append(Pit).Append('\n');
            }
            sb.Append(border).Append('\n');
            return sb.ToString();
        }

        /// <summary>One string per row, cells separated by commas: the server's format.</summary>
        public List<string> ToRows()
        {
            var rows = new List<string>(height);
            for (var r = 0; r < height; r++)
                rows.Add(string.Join(",", cells.GetRange(r * width, width)));
            return rows;
        }

        public static LevelData FromRows(IList<string> rows)
        {
            if (rows == null || rows.Count == 0)
                throw new ArgumentException("The level has no rows.");
            var level = new LevelData { height = rows.Count, width = rows[0].Split(',').Length };
            foreach (var row in rows)
            {
                var split = row.Split(',');
                if (split.Length != level.width)
                    throw new ArgumentException("The level's rows don't all have the same length.");
                foreach (var cell in split)
                    level.cells.Add(cell.Trim().ToUpperInvariant());
            }
            return level;
        }

        private static IEnumerable<string> Repeat(string s, int n)
        {
            for (var i = 0; i < n; i++)
                yield return s;
        }
    }
}
