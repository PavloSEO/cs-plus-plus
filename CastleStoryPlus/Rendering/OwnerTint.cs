using System.Collections.Generic;
using BepInEx.Configuration;
using Brix.Components;
using Brix.External.Factories;
using Brix.Game;
using Brix.Game.Components;
using Brix.Game.Storage;
using Brix.Lifecycle.Pooling;
using CastleStoryPlus.Core;
using UnityEngine;

namespace CastleStoryPlus.Rendering;

// Stockpiles, warehouses and weapon racks take a light tint of their owner's colour ([OwnerTint] Strength, half of the
// way, the colour brightened: wood is dark), so with several players everyone sees whose storage is whose: a red player's pallet is reddish, a blue one's
// bluish. Only the storage itself: the items on it keep their look. Every machine tints its own view, a few
// storages a frame: a storage is looked at again when its owner's colour changes, or after a while (a warehouse is
// built up part by part).
[Feature(Features.OwnerTint, Features.OwnerTintInfo)]
internal sealed class OwnerTint : MonoBehaviour
{
	private const int PerFrame = 8;

	private const float RecheckSeconds = 20f;

	// Wood is dark: the colour at its brightness alone came out muddy.
	private const float Brighten = 1.7f;

	private static ConfigEntry<float> _strength;

	private sealed class Tinted
	{
		public Color Colour;

		public float At;

		public readonly List<KeyValuePair<Renderer, Material[]>> Renderers = new List<KeyValuePair<Renderer, Material[]>>();
	}

	private static readonly Dictionary<GameObject, Tinted> Done = new Dictionary<GameObject, Tinted>();

	private readonly List<GameObject> _queue = new List<GameObject>();

	private readonly List<Renderer> _renderers = new List<Renderer>();

	private int _next;

	private static int Logged;

	private static void Enable()
	{
		_strength = Plugin.Cfg.Bind("OwnerTint", "Strength", 0.5f, new ConfigDescription("How far a stockpile, warehouse or weapon rack goes towards its owner's colour (0.5: half way).", new AcceptableValueRange<float>(0.05f, 1f)));
		Plugin.Root.AddComponent<OwnerTint>();
		GameSession.OnLeave(() => Done.Clear());
	}

	private void Update()
	{
		if (_next >= _queue.Count)
		{
			Refill();
			return;
		}
		for (int n = 0; n < PerFrame && _next < _queue.Count; n++, _next++)
		{
			GameObject go = _queue[_next];
			if (go != null && go.activeInHierarchy)
			{
				Look(go);
			}
		}
	}

	// Every storage of the game, to go through a few a frame.
	private void Refill()
	{
		if (_queue.Count > 0 && Logged == 0 && Time.frameCount % 600 == 0)
		{
			Plugin.Log.LogInfo("OwnerTint: " + _queue.Count + " storages, none tinted yet");
		}
		_queue.Clear();
		_next = 0;
		AutoList list = BrixSingleton<AutoList>.Instance;
		if (list == null)
		{
			return;
		}
		foreach (Factory.AssetKey kind in Economy.TeamStock.StorageKinds())
		{
			HashSet<GameObject> instances = list.GetInstances(kind);
			if (instances != null)
			{
				_queue.AddRange(instances);
			}
		}
	}

	private void Look(GameObject go)
	{
		Faction owner = Faction.GetFaction(go);
		if (owner == null || owner.isAI)
		{
			return;
		}
		Color colour = TeamTint.Deep(owner.FactionColor) * Brighten;
		if (Done.TryGetValue(go, out Tinted tinted) && tinted.Colour == colour && Time.time - tinted.At < RecheckSeconds)
		{
			return;
		}
		if (tinted == null)
		{
			tinted = new Tinted();
			Done[go] = tinted;
		}
		tinted.Colour = colour;
		tinted.At = Time.time;
		// Its own renderers: not those of an item on it (an item has a body of its own).
		go.GetComponentsInChildren(true, _renderers);
		int skipped = 0;
		bool first = tinted.Renderers.Count == 0;
		foreach (Renderer renderer in _renderers)
		{
			if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer || IsItem(renderer.transform, go.transform))
			{
				skipped++;
				continue;
			}
			int index = tinted.Renderers.FindIndex((KeyValuePair<Renderer, Material[]> r) => r.Key == renderer);
			if (index < 0)
			{
				tinted.Renderers.Add(new KeyValuePair<Renderer, Material[]>(renderer, renderer.sharedMaterials));
				index = tinted.Renderers.Count - 1;
			}
			TeamTint.Apply(renderer, tinted.Renderers[index].Value, colour, _strength.Value);
		}
		if (first && Logged++ < 6)
		{
			Plugin.Log.LogInfo("OwnerTint: " + go.name + " of " + owner.name + ": " + tinted.Renderers.Count + " renderer(s) tinted, " + skipped + " left alone" + (tinted.Renderers.Count > 0 ? ", picture " + (TeamTint.Copy(tinted.Renderers[0].Value.Length > 0 ? tinted.Renderers[0].Value[0] : null, colour, _strength.Value) != null ? "recoloured" : "not readable") : string.Empty));
		}
		_renderers.Clear();
		tinted.Renderers.RemoveAll((KeyValuePair<Renderer, Material[]> r) => r.Key == null);
	}

	// Whether the renderer draws what is stored rather than the storage: a stockpile draws its content under "Content"
	// and "Blocks" (RecepteurDisplay, next to its own "Base"), and a stored item with a body or a game component of its
	// own (a kit on a rack) is not the storage either.
	private static bool IsItem(Transform transform, Transform storage)
	{
		for (Transform t = transform; t != null && t != storage; t = t.parent)
		{
			if (t.name == "Content" || t.name == "Blocks" || t.GetComponent<Rigidbody>() != null)
			{
				return true;
			}
			GameComponent component = t.GetComponent<GameComponent>();
			if (component != null && !(component is RecepteurDisplay))
			{
				return true;
			}
		}
		return false;
	}
}
