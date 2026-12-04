using System;
using System.Collections.Generic;
using System.Linq;
using CastleStoryPlus.Building;
using NUnit.Framework;

namespace CastleStoryPlus.UnitTests.Building;

[TestFixture]
public class MasonryRulesTests
{
	private static readonly string[] Shapes = { "wall 8x4x1", "wall 7x3x2", "square 5x6", "square 4x9", "round 3x6", "round 5x10" };

	private static HashSet<Cell> Shape(string name)
	{
		string[] n = name.Split(' ')[1].Split('x');
		int a = int.Parse(n[0]);
		int b = int.Parse(n[1]);
		return name.StartsWith("wall") ? MasonryRules.Wall(a, b, int.Parse(n[2])) : name.StartsWith("square") ? MasonryRules.SquareTower(a, b) : MasonryRules.RoundTower(a, b);
	}

	[TestCaseSource(nameof(Shapes))]
	public void LayingFillsEveryCellOnce(string name)
	{
		HashSet<Cell> shape = Shape(name);
		List<Cell> filled = new List<Cell>();
		foreach (LaidPiece piece in MasonryRules.Lay(shape))
		{
			filled.Add(piece.First);
			if (piece.Piece == MasonryPiece.DoubleBrick)
			{
				filled.Add(piece.Second);
			}
		}
		Assert.That(filled, Is.Unique);
		Assert.That(new HashSet<Cell>(filled).SetEquals(shape), Is.True);
	}

	[TestCaseSource(nameof(Shapes))]
	public void ABrickFillsTwoNeighboursOnOneLayer(string name)
	{
		HashSet<Cell> shape = Shape(name);
		foreach (LaidPiece piece in MasonryRules.Lay(shape).Where(p => p.Piece == MasonryPiece.DoubleBrick))
		{
			Cell d = piece.Second - piece.First;
			Assert.That(d.Y, Is.EqualTo(0));
			Assert.That(Math.Abs(d.X) + Math.Abs(d.Z), Is.EqualTo(1));
		}
	}

	[TestCaseSource(nameof(Shapes))]
	public void MostOfAStructureIsDoubleBricks(string name)
	{
		HashSet<Cell> shape = Shape(name);
		Dictionary<MasonryPiece, int> bill = MasonryRules.Bill(MasonryRules.Lay(shape));
		bill.TryGetValue(MasonryPiece.Brick, out int singles);
		bill.TryGetValue(MasonryPiece.DoubleBrick, out int doubles);
		Assert.That(singles + 2 * doubles, Is.EqualTo(shape.Count));
		Assert.That(singles, Is.LessThan(shape.Count / 4 + 2));
	}

	[Test]
	public void TheJointsOfAWallAreStaggered()
	{
		List<LaidPiece> pieces = MasonryRules.Lay(MasonryRules.Wall(8, 2, 1));
		List<int> starts0 = pieces.Where(p => p.First.Y == 0 && p.Piece == MasonryPiece.DoubleBrick).Select(p => p.First.X).ToList();
		List<int> starts1 = pieces.Where(p => p.First.Y == 1 && p.Piece == MasonryPiece.DoubleBrick).Select(p => p.First.X).ToList();
		Assert.That(starts0, Is.EqualTo(new[] { 0, 2, 4, 6 }));
		Assert.That(starts1, Is.EqualTo(new[] { 1, 3, 5 }));
		Assert.That(pieces.Where(p => p.First.Y == 1 && p.Piece == MasonryPiece.Brick).Select(p => p.First.X), Is.EqualTo(new[] { 0, 7 }));
	}

	[Test]
	public void OddLayersRunAlongZWhereTheyCan()
	{
		List<LaidPiece> pieces = MasonryRules.Lay(MasonryRules.Wall(2, 2, 2));
		Assert.That(pieces.Where(p => p.First.Y == 0).All(p => p.Second - p.First == new Cell(1, 0, 0)), Is.True);
		Assert.That(pieces.Where(p => p.First.Y == 1).All(p => p.Second - p.First == new Cell(0, 0, 1)), Is.True);
	}

	[Test]
	public void LayingIsTheSameEveryTime()
	{
		HashSet<Cell> tower = MasonryRules.RoundTower(4, 7);
		List<LaidPiece> a = MasonryRules.Lay(tower);
		List<LaidPiece> b = MasonryRules.Lay(tower.Reverse());
		Assert.That(b.Select(p => (p.Piece, p.First, p.Second)), Is.EqualTo(a.Select(p => (p.Piece, p.First, p.Second))));
	}

	[Test]
	public void ASquareTowerIsHollowWithAFloorAndADoor()
	{
		HashSet<Cell> tower = MasonryRules.SquareTower(5, 6);
		Assert.That(tower.Count(c => c.Y == 0), Is.EqualTo(25));
		Assert.That(tower.Any(c => c.Y > 0 && c.X > 0 && c.X < 4 && c.Z > 0 && c.Z < 4), Is.False);
		Assert.That(tower.Contains(new Cell(2, 1, 0)), Is.False);
		Assert.That(tower.Contains(new Cell(2, 2, 0)), Is.False);
		Assert.That(tower.Contains(new Cell(2, 3, 0)), Is.True);
		Assert.That(tower.Count(c => c.Y == 5), Is.EqualTo(16));
	}

	[Test]
	public void ARoundTowerIsSymmetricAboveTheDoor()
	{
		const int r = 4;
		HashSet<Cell> tower = MasonryRules.RoundTower(r, 7);
		foreach (Cell c in tower.Where(c => c.Y >= 3))
		{
			int dx = c.X - r;
			int dz = c.Z - r;
			Assert.That(tower.Contains(new Cell(r - dz, c.Y, r + dx)), Is.True, "quarter turn of " + c);
		}
		Assert.That(tower.Contains(new Cell(r, 1, 0)), Is.False);
		Assert.That(tower.Contains(new Cell(r, r, r)), Is.False);
	}

	[TestCase(2)]
	[TestCase(3)]
	[TestCase(6)]
	public void ARoundWallIsClosedSideToSide(int radius)
	{
		HashSet<Cell> tower = MasonryRules.RoundTower(radius, 5);
		Cell[] around = { new Cell(1, 0, 0), new Cell(-1, 0, 0), new Cell(0, 0, 1), new Cell(0, 0, -1) };
		foreach (Cell c in tower.Where(c => c.Y == 4))
		{
			Assert.That(around.Count(d => tower.Contains(c + d)), Is.GreaterThanOrEqualTo(2), "wall cell " + c);
		}
	}

	[TestCase(2, 5)]
	[TestCase(5, 0)]
	public void TooSmallTowersAreEmpty(int size, int height)
	{
		Assert.That(MasonryRules.SquareTower(size, height), Is.Empty);
		Assert.That(MasonryRules.RoundTower(size - 1, height), Is.Empty);
	}

	[Test]
	public void MerlonsStandOnEveryOtherRimCellOfTheTop()
	{
		HashSet<Cell> tower = MasonryRules.SquareTower(5, 6);
		List<Cell> merlons = MasonryRules.Merlons(tower);
		Assert.That(merlons.All(m => m.Y == 6), Is.True);
		Assert.That(merlons.All(m => tower.Contains(new Cell(m.X, 5, m.Z))), Is.True);
		Assert.That(merlons.Count, Is.EqualTo(8));
		HashSet<Cell> set = new HashSet<Cell>(merlons);
		Assert.That(merlons.Any(m => set.Contains(m + new Cell(1, 0, 0)) || set.Contains(m + new Cell(0, 0, 1))), Is.False);
	}

	[Test]
	public void TheBillCountsEachPiece()
	{
		List<LaidPiece> pieces = new List<LaidPiece>
		{
			new LaidPiece(MasonryPiece.DoubleBrick, new Cell(0, 0, 0), new Cell(1, 0, 0)),
			new LaidPiece(MasonryPiece.DoubleBrick, new Cell(2, 0, 0), new Cell(3, 0, 0)),
			new LaidPiece(MasonryPiece.Brick, new Cell(4, 0, 0), new Cell(4, 0, 0)),
		};
		Dictionary<MasonryPiece, int> bill = MasonryRules.Bill(pieces);
		Assert.That(bill[MasonryPiece.DoubleBrick], Is.EqualTo(2));
		Assert.That(bill[MasonryPiece.Brick], Is.EqualTo(1));
		Assert.That(bill.ContainsKey(MasonryPiece.Merlon), Is.False);
	}
}
