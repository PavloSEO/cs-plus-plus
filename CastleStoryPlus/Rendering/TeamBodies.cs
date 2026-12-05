using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Game.AI;
using Brix.Game.Components;
using CastleStoryPlus.Core;
using CastleStoryPlus.UI;
using HarmonyLib;
using UnityEngine;

namespace CastleStoryPlus.Rendering;

// Bricktrons in their team's colour: the body is tinted in the colour of its crystal (the faction colour the game gives
// the scarf), so with many players it shows at a glance whose bricktrons run past: blue for blue, red for red. The
// body picture is recoloured by brightness (TextureRecolour), [TeamBodies] Strength of the way (below 1 mixes in the
// yellow, which turns blue green), brightened by [TeamBodies] Boost so a dark colour does not turn the body
// black. The scarf then goes a neutral off-white ([TeamBodies] NeutralScarves) for contrast. Done where the game
// colours the scarf (when a bricktron gets or changes team), on every machine; the recoloured material is shared by
// every bricktron of the colour.
[Feature(Features.TeamBodies, Features.TeamBodiesInfo)]
[HarmonyPatch(typeof(ScarfFactionColoring), nameof(ScarfFactionColoring.UpdateColor))]
internal static class TeamBodies
{
	private static ConfigEntry<float> _boost;

	private static ConfigEntry<float> _strength;

	private static ConfigEntry<bool> _neutralScarves;

	private static readonly Color Neutral = new Color(0.93f, 0.92f, 0.88f, 1f);

	// The body's own materials, before any team colour.
	private static readonly Dictionary<Renderer, Material[]> Originals = new Dictionary<Renderer, Material[]>();

	private static readonly Dictionary<Material, Dictionary<Color, Material>> Painted = new Dictionary<Material, Dictionary<Color, Material>>();

	private static void Enable()
	{
		_boost = Plugin.Cfg.Bind("TeamBodies", "Boost", 1.35f, new ConfigDescription("How bright the team colour is painted on the body (1: the picture's own brightness).", new AcceptableValueRange<float>(0.5f, 2.5f)));
		_strength = Plugin.Cfg.Bind("TeamBodies", "Strength", 1f, new ConfigDescription("How far the body goes towards the team colour (1: fully painted, lower keeps more of the bricktron's own look).", new AcceptableValueRange<float>(0.2f, 1f)));
		_neutralScarves = Plugin.Cfg.Bind("TeamBodies", "NeutralScarves", true, "Scarves in a neutral off-white instead of the team colour (the body shows the team).");
		// Bricktrons of the next map are other renderers (the painted materials stay: they are per picture).
		GameSession.OnLeave(() => Originals.Clear());
	}

	// The scarf takes the neutral colour; the team colour is kept for the body.
	private static void Prefix(ref Color newColor, out Color __state)
	{
		__state = newColor;
		if (_neutralScarves != null && _neutralScarves.Value)
		{
			newColor = Neutral;
		}
	}

	private static void Postfix(ScarfFactionColoring __instance, Color __state)
	{
		Color newColor = __state;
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

	// The team colour, saturated and at full value: the game's light blue on the yellow body's brightness came out a
	// pale turquoise. The hue stays (blue stays blue, red red); mixing with the yellow picture is what turns blue
	// green, so Strength defaults to 1 and the shading comes from the picture's brightness alone.
	private static Color Deep(Color colour)
	{
		Color.RGBToHSV(colour, out float hue, out float saturation, out float value);
		return Color.HSVToRGB(hue, Mathf.Max(saturation, 0.85f), 1f);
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
		Texture2D picture = (property != null) ? TextureRecolour.Recoloured(original.GetTexture(property), Deep(colour) * _boost.Value, false, "team", _strength.Value) : null;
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
