using System;
using System.Collections.Generic;

namespace CastleStoryPlus.Building;

// A cell of a structure in blocks: x east, y up, z north.
internal readonly struct Cell : IEquatable<Cell>
{
	public readonly int X;
	public readonly int Y;
	public readonly int Z;

	public Cell(int x, int y, int z)
	{
		X = x;
		Y = y;
		Z = z;
	}

	public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

	public static Cell operator -(Cell a, Cell b) => new Cell(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

	public static bool operator ==(Cell a, Cell b) => a.Equals(b);

	public static bool operator !=(Cell a, Cell b) => !a.Equals(b);

	public bool Equals(Cell other) => X == other.X && Y == other.Y && Z == other.Z;

	public override bool Equals(object obj) => obj is Cell other && Equals(other);

	public override int GetHashCode() => (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);

	public override string ToString() => "(" + X + ", " + Y + ", " + Z + ")";
}

internal enum MasonryPiece
{
	Brick,
	DoubleBrick,
	Merlon,
}

// One block of a laid structure: a single brick or merlon fills First; a 1x2 brick fills First and Second.
internal readonly struct LaidPiece
{
	public readonly MasonryPiece Piece;
	public readonly Cell First;
	public readonly Cell Second;

	public LaidPiece(MasonryPiece piece, Cell first, Cell second)
	{
		Piece = piece;
		First = first;
		Second = second;
	}
}

// Pure rules of generated stone structures (docs/GeneratedStructures.md, docs/specs/blueprint-library.md): the shapes
// of the starter blueprints cell by cell, and how a mason lays them in 1x2 bricks in a bond.
internal static class MasonryRules
{
	private static readonly Cell East = new Cell(1, 0, 0);
	private static readonly Cell North = new Cell(0, 0, 1);

	// ---- laying

	// Lays the cells layer by layer from the bottom in 1x2 bricks: along x on even layers and along z on odd ones,
	// a brick starting where (x or z) + y is even, so the joints are staggered. Where the bond's way does not fit the
	// other way is used, then a free neighbour that ends its run; a cell no brick fits is a single brick.
	public static List<LaidPiece> Lay(IEnumerable<Cell> cells)
	{
		HashSet<Cell> stone = new HashSet<Cell>(cells);
		List<Cell> order = new List<Cell>(stone);
		order.Sort((a, b) => (a.Y != b.Y) ? a.Y.CompareTo(b.Y) : ((a.X != b.X) ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z)));
		HashSet<Cell> laid = new HashSet<Cell>();
		List<LaidPiece> pieces = new List<LaidPiece>();
		foreach (Cell cell in order)
		{
			if (laid.Contains(cell))
			{
				continue;
			}
			Cell along = (cell.Y % 2 == 0) ? East : North;
			Cell across = (cell.Y % 2 == 0) ? North : East;
			Cell? partner = Partner(stone, laid, cell, along, true) ?? Partner(stone, laid, cell, across, true) ?? Partner(stone, laid, cell, along, false) ?? Partner(stone, laid, cell, across, false);
			laid.Add(cell);
			if (partner.HasValue)
			{
				laid.Add(partner.Value);
				pieces.Add(new LaidPiece(MasonryPiece.DoubleBrick, cell, partner.Value));
			}
			else
			{
				pieces.Add(new LaidPiece(MasonryPiece.Brick, cell, cell));
			}
		}
		return JoinSingles(pieces);
	}

	// Two single bricks side by side on one layer become one 1x2 brick (round walls step diagonally, so the bond
	// leaves many of them).
	private static List<LaidPiece> JoinSingles(List<LaidPiece> pieces)
	{
		HashSet<Cell> singles = new HashSet<Cell>();
		foreach (LaidPiece piece in pieces)
		{
			if (piece.Piece == MasonryPiece.Brick)
			{
				singles.Add(piece.First);
			}
		}
		Cell[] around = { East, North, new Cell(-1, 0, 0), new Cell(0, 0, -1) };
		List<LaidPiece> joined = new List<LaidPiece>(pieces.Count);
		foreach (LaidPiece piece in pieces)
		{
			if (piece.Piece != MasonryPiece.Brick)
			{
				joined.Add(piece);
				continue;
			}
			if (!singles.Remove(piece.First))
			{
				continue;
			}
			Cell? partner = null;
			foreach (Cell direction in around)
			{
				if (singles.Contains(piece.First + direction))
				{
					partner = piece.First + direction;
					break;
				}
			}
			if (partner.HasValue)
			{
				singles.Remove(partner.Value);
				joined.Add(new LaidPiece(MasonryPiece.DoubleBrick, piece.First, partner.Value));
			}
			else
			{
				joined.Add(piece);
			}
		}
		return joined;
	}

	// The next cell in the direction, if it is stone not yet laid (staggered: only from a cell where a brick starts on
	// this layer).
	private static Cell? Partner(HashSet<Cell> stone, HashSet<Cell> laid, Cell cell, Cell direction, bool staggered)
	{
		Cell next = cell + direction;
		if (!stone.Contains(next) || laid.Contains(next))
		{
			return null;
		}
		int position = (direction.X != 0) ? cell.X : cell.Z;
		if (staggered && ((position + cell.Y) & 1) != 0)
		{
			return null;
		}
		// Out of the bond only where the next cell ends the run (else it would be a single brick anyway): a run that
		// starts off the bond begins with a single brick, so its joints stay staggered against the layer below.
		Cell after = next + direction;
		if (!staggered && stone.Contains(after) && !laid.Contains(after))
		{
			return null;
		}
		return next;
	}

	// The blocks a structure costs, by piece.
	public static Dictionary<MasonryPiece, int> Bill(IEnumerable<LaidPiece> pieces)
	{
		Dictionary<MasonryPiece, int> bill = new Dictionary<MasonryPiece, int>();
		foreach (LaidPiece piece in pieces)
		{
			bill.TryGetValue(piece.Piece, out int count);
			bill[piece.Piece] = count + 1;
		}
		return bill;
	}

	// ---- shapes (the lowest layer is y = 0, the south-west corner x = z = 0)

	// A straight wall along x.
	public static HashSet<Cell> Wall(int length, int height, int thickness)
	{
		HashSet<Cell> cells = new HashSet<Cell>();
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < length; x++)
			{
				for (int z = 0; z < thickness; z++)
				{
					cells.Add(new Cell(x, y, z));
				}
			}
		}
		return cells;
	}

	// A square tower side x side: a full floor at y = 0, walls one block thick up to the height, and a door two
	// high in the middle of the south wall (z = 0).
	public static HashSet<Cell> SquareTower(int side, int height)
	{
		HashSet<Cell> cells = new HashSet<Cell>();
		if (side < 3 || height < 1)
		{
			return cells;
		}
		for (int x = 0; x < side; x++)
		{
			for (int z = 0; z < side; z++)
			{
				cells.Add(new Cell(x, 0, z));
				bool rim = x == 0 || z == 0 || x == side - 1 || z == side - 1;
				for (int y = 1; rim && y < height; y++)
				{
					cells.Add(new Cell(x, y, z));
				}
			}
		}
		Door(cells, new Cell(side / 2, 1, 0));
		return cells;
	}

	// A round tower around (radius, radius): a full disc at y = 0, a ring one block thick up to the height, and a
	// door two high on the south side.
	public static HashSet<Cell> RoundTower(int radius, int height)
	{
		HashSet<Cell> cells = new HashSet<Cell>();
		if (radius < 2 || height < 1)
		{
			return cells;
		}
		for (int dx = -radius; dx <= radius; dx++)
		{
			for (int dz = -radius; dz <= radius; dz++)
			{
				if (!InDisc(dx, dz, radius))
				{
					continue;
				}
				cells.Add(new Cell(radius + dx, 0, radius + dz));
				// The ring: disc cells touching a cell outside it, even at a corner, so the wall is closed side to side.
				bool rim = false;
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						rim |= !InDisc(dx + i, dz + j, radius);
					}
				}
				for (int y = 1; rim && y < height; y++)
				{
					cells.Add(new Cell(radius + dx, y, radius + dz));
				}
			}
		}
		Door(cells, new Cell(radius, 1, 0));
		return cells;
	}

	private static bool InDisc(int dx, int dz, int radius)
	{
		return dx * dx + dz * dz <= (radius + 0.5f) * (radius + 0.5f);
	}

	private static void Door(HashSet<Cell> cells, Cell bottom)
	{
		cells.Remove(bottom);
		cells.Remove(bottom + new Cell(0, 1, 0));
	}

	// Merlons on the top of a structure: every other cell of its highest layer's rim (cells with a neighbour on the
	// same layer missing), by the parity of x + z, one layer above it.
	public static List<Cell> Merlons(HashSet<Cell> cells)
	{
		List<Cell> merlons = new List<Cell>();
		int top = int.MinValue;
		foreach (Cell cell in cells)
		{
			top = Math.Max(top, cell.Y);
		}
		foreach (Cell cell in cells)
		{
			if (cell.Y != top || ((cell.X + cell.Z) & 1) != 0 || !OnRim(cells, cell))
			{
				continue;
			}
			merlons.Add(new Cell(cell.X, top + 1, cell.Z));
		}
		merlons.Sort((a, b) => (a.X != b.X) ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
		return merlons;
	}

	private static bool OnRim(HashSet<Cell> cells, Cell cell)
	{
		return !cells.Contains(cell + East) || !cells.Contains(cell - East) || !cells.Contains(cell + North) || !cells.Contains(cell - North);
	}
}
