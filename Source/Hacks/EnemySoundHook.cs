using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SuisHack.Hacks
{
	[HarmonyPatch]
	public static class EnemySoundHook
	{
		public static bool Enabled = true;
		public static float BarkCooldown = 1.2f;

		// Spawn sound deduplication
		private const int SPAWN_SE_KIND = 290; // ESEKind used by EnemyActionAppear4 for spawn SE
		private const int EXPLOSION_SE_KIND = 199; // ESEKind used by ExplosiveObject.Damage for explosion SE
		private const float SPAWN_VO_COOLDOWN = 1.2f;
		private static float _lastSpawnVoTime = -999f;
		private static readonly Dictionary<int, float> _lastBarkTimes = new Dictionary<int, float>();

		[HarmonyPrefix]
		[HarmonyPatch(typeof(Enemy), nameof(Enemy.PlayVO))]
		public static bool PlayVOPrefix(Enemy __instance, string messageId, ref GameObject __state)
		{
			if (!Enabled)
				return true;

			// Per-enemy bark cooldown, but we skip death VO
			if (BarkCooldown > 0f && messageId != __instance.m_deathVO)
			{
				int id = __instance.GetInstanceID();
				float now = Time.time;

				// Apply cooldown for "barks"
				if (_lastBarkTimes.TryGetValue(id, out float lastTime) && now - lastTime < BarkCooldown)
					return false; 

				_lastBarkTimes[id] = now;
			}

			__state = __instance.m_voObject;
			__instance.m_voObject = null;
			return true;
		}

		[HarmonyPostfix]
		[HarmonyPatch(typeof(Enemy), nameof(Enemy.PlayVO))]
		public static void PlayVOPostfix(Enemy __instance, GameObject __state)
		{
			if (!Enabled)
				return;

			// If PlayVO didn't assign a new VO object (early return), restore the old reference
			// so OnDestroy can still properly track it.
			if (__instance.m_voObject == null && __state != null)
			{
				__instance.m_voObject = __state;
				return;
			}
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(Enemy), nameof(Enemy.OnDestroy))]
		public static void OnDestroyPrefix(Enemy __instance)
		{
			if (!Enabled)
				return;

			// Required, since we try and keep bark and their times, so if enemies is destroyed
			// This should go with it, so we don't end with dictionary ever growing
			_lastBarkTimes.Remove(__instance.GetInstanceID());
			__instance.m_voObject = null;
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(Enemy), nameof(Enemy.PlaySE))]
		public static void PlaySEPrefix(ESEKind kind, ref SoundSe.ESameKindCheck eSameKindCheck)
		{
			if (!Enabled)
				return;

			// This tries to remove overlapping spawn sounds
			// Loving how this is outside of kind enum as well
			if ((int)kind == SPAWN_SE_KIND)
			{
				eSameKindCheck = SoundSe.ESameKindCheck.eEARLY;
				return;
			}

			if (eSameKindCheck == SoundSe.ESameKindCheck.eLATE || eSameKindCheck == SoundSe.ESameKindCheck.eLATE_IMMEDIATE)
				eSameKindCheck = SoundSe.ESameKindCheck.eNONE;
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(EnemyAction), nameof(EnemyAction.PlayVoRandom))]
		public static bool PlayVoRandomPrefix(EnemyAction __instance)
		{
			if (!Enabled)
				return true;

			// Only deduplicate spawn/appear barks, not attack or other action barks.
			// This naming is fuckin' stupid btw and I have no idea how these developers
			// even finished the project
			if (!(__instance is EnemyActionAppear
				|| __instance is EnemyActionAppear2
				|| __instance is EnemyActionAppear3
				|| __instance is EnemyActionAppear4))
				return true;

			//Bark cooldown
			float now = Time.time;
			if (now - _lastSpawnVoTime < SPAWN_VO_COOLDOWN)
				return false;

			_lastSpawnVoTime = now;
			return true;
		}

		[HarmonyPrefix]
		[HarmonyPatch(typeof(SoundSe), nameof(SoundSe.PlaySE),
			new Type[] { typeof(ESEKind), typeof(SoundSe.EMixerType), typeof(SoundSeObject.ESeType), typeof(float), typeof(SoundSe.ESameKindCheck), typeof(SoundSeObject.ESeGroup) })]
		public static void SoundSePlaySEExplosionPrefix(ESEKind kind, ref SoundSe.ESameKindCheck eSameKindCheck)
		{
			if (!Enabled)
				return;

			// Changes the explosion SE kind's ESameKindCheck to eEARLY (skip if already playing) in order to prevent explosions stacking up into an extremely loud mess.
			if ((int)kind == EXPLOSION_SE_KIND)
				eSameKindCheck = SoundSe.ESameKindCheck.eEARLY;
		}
	}
}
