using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Chat;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeavyLift
{
    // Says in the main menu that the mod is running, and tells players who join without it what they are missing.
    // Everyone with the mod says hello to a host that has it. Whoever stays silent gets one private chat line, which the plain game can show.
    class Greet : MonoBehaviour
    {
        public const string Version = "0.8.7";
        public const string Mark = "#heavylift-hello";      // tells joining players that this host understands the hello
        struct Hello { public string Version; }

        static readonly Dictionary<INetworkPlayer, string> known = new Dictionary<INetworkPlayer, string>();
        static readonly List<(INetworkPlayer who, float at)> waiting = new List<(INetworkPlayer, float)>();
        bool said; float next; NetworkServer heard; TextMeshProUGUI label;

        public static void Fit(Harmony h)
        {
            var g = new GameObject("GoliathGreeter"); DontDestroyOnLoad(g); g.hideFlags = HideFlags.HideAndDontSave; g.AddComponent<Greet>();
            try
            {
                Writer<Hello>.Write = (w, m) => w.WriteString(m.Version); Reader<Hello>.Read = r => new Hello { Version = r.ReadString() };
                h.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption), "SpawnCharacter"), postfix: new HarmonyMethod(typeof(Greet), nameof(Joined)));
            }
            catch (Exception x) { Plugin.Log.LogWarning("Players without the mod will not be told: " + x.Message); }
        }

        public static void Joined(INetworkPlayer networkPlayer)
        {
            if (Builder.Def == null || networkPlayer == null || networkPlayer.IsHost || !Plugin.TellOthers.Value) return;
            waiting.Add((networkPlayer, Time.unscaledTime + 12f));
        }

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
            try { Menu(); } catch (Exception x) { Plugin.Log.LogWarning("Menu line: " + x.Message); next = Time.unscaledTime + 60f; }
            try { Net(); } catch (Exception x) { Plugin.Log.LogWarning("Hello: " + x.Message); next = Time.unscaledTime + 30f; }
        }

        void Net()
        {
            var n = NetworkManagerNuclearOption.i; if (n == null) return;
            if (!n.Server.Active) { heard = null; known.Clear(); waiting.Clear(); }
            else if (heard == null)
            {
                heard = n.Server; n.Server.MessageHandler.RegisterHandler<Hello>((p, m) => { known[p] = m.Version; Plugin.Log.LogInfo($"{p} has Goliath {m.Version}"); }, false);
            }
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var (who, at) = waiting[i]; if (Time.unscaledTime < at) continue; waiting.RemoveAt(i);
                if (!n.Server.Players.Contains(who)) continue; known.TryGetValue(who, out var v); if (v == Version) continue;
                string say = v == null ? $"This lobby uses the VL-85 Goliath helicopter mod, version {Version}. You need it to see and fly the Goliath. Get it in NOMM (Nuclear Option Mod Manager), then join again."
                                       : $"Your VL-85 Goliath is version {v}, this lobby has {Version}. Update it in NOMM so you both have the same one.";
                NetworkSceneSingleton<ChatManager>.i.RpcTargetServerMessage(who, say, false); Plugin.Log.LogInfo($"Told {who} about the Goliath ({(v ?? "no hello")})");
            }
            if (n.Server.Active || !n.Client.Active) { said = false; return; }
            if (said || Builder.Def == null || n.Client.Player == null || !n.Client.Player.IsAuthenticated) return;
            if (!FactionRegistry.GetAllHQs().Any(q => q != null && q.restrictedAircraft != null && q.restrictedAircraft.Contains(Mark))) return;
            n.Client.Player.Send(new Hello { Version = Version }); said = true; Plugin.Log.LogInfo("Said hello to the host.");
        }

        void Menu()
        {
            bool menu = GameManager.gameState == GameState.Menu && MainMenu.State == MainMenu.LoadingState.Loaded;
            if (label == null)
            {
                if (!menu || TMP_Settings.defaultFontAsset == null) return;
                var c = new GameObject("GoliathMenuLine", typeof(Canvas), typeof(CanvasScaler)); c.transform.SetParent(transform, false);
                var cv = c.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 50;
                var cs = c.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920, 1080); cs.matchWidthOrHeight = 1f;
                label = new GameObject("text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>(); label.raycastTarget = false; label.fontSize = 20; label.alignment = TextAlignmentOptions.BottomRight; label.textWrappingMode = TextWrappingModes.NoWrap;
                var r = label.rectTransform; r.SetParent(c.transform, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0); r.anchoredPosition = new Vector2(-24, 18); r.sizeDelta = new Vector2(700, 30);
            }
            if (label.enabled != menu) label.enabled = menu; if (!menu) return;
            bool ok = Builder.Def != null; label.text = ok ? $"VL-85 Goliath {Version} is loaded" : $"VL-85 Goliath {Version} could not load"; label.color = ok ? new Color(0.75f, 0.9f, 0.75f, 0.9f) : new Color(1f, 0.45f, 0.35f, 1f);
        }
    }
}
