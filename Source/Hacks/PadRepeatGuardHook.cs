using HarmonyLib;
using UnityEngine;

namespace SuisHack.Hacks
{
	[HarmonyPatch]
	public static class PadRepeatGuardHook
	{
		public static float FirstRepeatDelay = 0.25f;
		public static float RepeatInterval = 0.1f;

		private const int MAX_KEYS = 32;

		private static float[] _pressTime = new float[MAX_KEYS];
		private static float[] _lastRepeatTime = new float[MAX_KEYS];
		private static bool[] _hasRepeated = new bool[MAX_KEYS];
		private static bool _initialized = false;

		[HarmonyPostfix]
		[HarmonyPatch(typeof(PadInput), "Update")]
		public static void UpdatePostfix(PadInput __instance)
		{
			if (!_initialized)
			{
				PadInput.scREPEAT_FIRST_WAIT = 1;
				PadInput.scREPEAT_NEXT_WAIT = 1;
				_initialized = true;
			}

			float now = Time.unscaledTime;

			uint cur = (uint)__instance.m_curKeyFlag;
			uint pre = (uint)__instance.m_preKeyFlag;
			uint trigger = cur & ~pre;
			uint released = ~cur & pre;

			for (int i = 0; i < MAX_KEYS; i++)
			{
				uint bit = 1u << i;
				if ((trigger & bit) != 0)
				{
					_pressTime[i] = now;
					_lastRepeatTime[i] = now;
					_hasRepeated[i] = false;
				}
				else if ((released & bit) != 0)
				{
					_hasRepeated[i] = false;
				}
			}

			uint rep = (uint)__instance.m_repKeyFlag;
			uint repeatOnly = rep & ~trigger;
			if (repeatOnly == 0)
				return;

			uint filtered = rep;

			for (int i = 0; i < MAX_KEYS; i++)
			{
				uint bit = 1u << i;
				if ((repeatOnly & bit) == 0)
					continue;

				float referenceTime = _hasRepeated[i] ? _lastRepeatTime[i] : _pressTime[i];
				float required = _hasRepeated[i] ? RepeatInterval : FirstRepeatDelay;

				if (now - referenceTime < required)
				{
					filtered &= ~bit;
				}
				else
				{
					_lastRepeatTime[i] = now;
					_hasRepeated[i] = true;
				}
			}

			if (filtered != rep)
				__instance.m_repKeyFlag = (PadInput.EPadKeyFlag)filtered;
		}
	}
}
