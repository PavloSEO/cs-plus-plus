using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Game.AI;
using Brix.Game.Components;
using CastleStoryPlus.Core;
using CastleStoryPlus.UI;
using HarmonyLib;
using UnityEngine;

namespace CastleStoryPlus.Rendering;

// Bricktrons in their team's colour: the body is painted in the colour of its crystal (the faction colour the scarf
// already has), so with many players it shows at a glance whose bricktrons run past: blue for blue, red for red.
// The body picture is recoloured by brightness (TextureRecolour), shading kept, brightened by [TeamBodies] Boost so
// a dark colour does not turn the body black. Done where the game colours the scarf (when a bricktron gets or
// changes team), on every machine; the recoloured material is shared by every bricktron of the colour.
[Feature(Features.TeamBodies, Features.TeamBodiesInfo)]
[HarmonyPatch(typeof(ScarfFactionColoring), nameof(ScarfFactionColoring.UpdateColor))]
internal static class TeamBodies
{
	private static ConfigEntry<float> _boost;

	// The body's own materials, before any team colour.
	private static readonly Dictionary<Renderer, Material[]> Originals = new Dictionary<Renderer, Material[]>();

	private static readonly Dictionary<Material, Dictionary<Color, Material>> Painted = new Dictionary<Material, Dictionary<Color, Material>>();

	private static void Enable()
	{
		_boost = Plugin.Cfg.Bind("TeamBodies", "Boost", 1.35f, new ConfigDescription("How bright the team colour is painted on the body (1: the picture's own brightness).", new AcceptableValueRange<float>(0.5f, 2.5f)));
		// Bricktrons of the next map are other renderers (the painted materials stay: they are per picture).
		GameSession.OnLeave(() => Originals.Clear());
	}

	private static void Postfix(ScarfFactionColoring __instance, Color newColor)
	{
		Labor labor = (__instance != null) ? __instance.GetComponentInParent<Labor>() : null;
		if (labor == null)
		{
			return;
		}
		// The body only (armour, tools and the scarf keep their own colours).
		SkinnedMeshRenderer body = Upgrades.ArmourModels.BodyOf(labor);
		if (body != null && body != __instance.scarfRenderer)
		{
			Paint(body, newColor);
		}
	}

	private static void Paint(Renderer body, Color colour)
	{
		if (!Originals.TryGetValue(body, out Material[] originals))
		{
			originals = body.sharedMaterials;
			Originals[body] = originals;
		}
		Material[] materials = new Material[originals.Length];
		for (int i = 0; i < originals.Length; i++)
		{
			materials[i] = PaintedCopy(originals[i], colour) ?? originals[i];
		}
		body.sharedMaterials = materials;
	}

	// A copy of the material with its picture in the colour, made once per material and colour; null if it has no
	// readable picture.
	private static Material PaintedCopy(Material original, Color colour)
	{
		if (original == null)
		{
			return null;
		}
		if (!Painted.TryGetValue(original, out Dictionary<Color, Material> copies))
		{
			copies = new Dictionary<Color, Material>();
			Painted[original] = copies;
		}
		if (copies.TryGetValue(colour, out Material made))
		{
			return made;
		}
		string property = TextureRecolour.TextureProperty(original);
		Texture2D picture = (property != null) ? TextureRecolour.Recoloured(original.GetTexture(property), colour * _boost.Value, false, "team") : null;
		if (picture != null)
		{
			made = new Material(original)
			{
				name = original.name + " (team)"
			};
			made.SetTexture(property, picture);
		}
		copies[colour] = made;
		return made;
	}
}
