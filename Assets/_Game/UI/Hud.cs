using System.Collections.Generic;
using Emberveil.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Everything on screen during a match, and the bridge from fingers to <see cref="HeroInput"/>.</summary>
    public sealed class Hud : MonoBehaviour
    {
        sealed class Skill
        {
            public SkillButton Button;
            public RectTransform Root;
            public Image Icon, Shade, Ring;
            public TMP_Text Time, Rank;
            public int ShownSecond = -1, ShownRank = -1;
            public bool WasReady;
        }

        sealed class Face
        {
            public Image Frame, Picture;
            public TMP_Text Timer;
        }

        /// <summary>A power the player carries for a while, with the time it lasts.</summary>
        sealed class Power
        {
            public RectTransform Root;
            public Image Icon, Ring;
            public TMP_Text Time;
            public BuffKind Kind;
            public float Full;
        }

        MatchRunner _runner;
        readonly Power[] _powers = new Power[4];
        GroundMarkers _markers;
        CameraRig _rig;
        RectTransform _root, _cancel;
        TouchStick _stick;
        HoldButton _attack, _attackMinions, _attackTowers;
        readonly Skill[] _skills = new Skill[3];
        readonly Face[] _faces = new Face[10];
        TMP_Text _clock, _scoreDawn, _scoreDusk, _kda, _gold, _fps, _bridgeTimer, _recallText, _defeatTime, _levelText, _hpText, _manaText;
        Image _hpFill, _manaFill, _xpFill, _recallFill, _quickIcon, _hurt, _cancelImage;
        RectTransform _quickBuy, _recallBar, _defeat;
        TMP_Text _quickText;
        /// <summary>The map keeps its own proportions, inside a frame of 6 on every side.</summary>
        const float MapHeight = 240f, PanelWidth = MapHeight * Minimap.ShownWidth / Minimap.ShownHeight + 12f;
        Minimap _minimap;
        Vector3? _lookAt;
        int _queuedSlot = -1, _quickItem = -2, _shownGold = -1, _shownSecond = -1;
        Vec2 _queuedAim;
        float _queuedUntil, _fpsTime, _lastHp;
        int _fpsFrames;
        bool _aiming;

        public Announcer Announcer { get; private set; }
        public ShopPanel Shop { get; private set; }
        public Scoreboard Scoreboard { get; private set; }
        public System.Action PausePressed;

        // Lets automated checks drive the hero the same way a thumb does.
        [System.NonSerialized] public Vector2? StickOverride;

        // ---- Building ----------------------------------------------------------------------

        public void Build(MatchRunner runner, GroundMarkers markers, CameraRig rig)
        {
            _runner = runner;
            _markers = markers;
            _rig = rig;
            _root = (RectTransform)transform;

            _hurt = UiKit.Picture(UiKit.Fill(_root, "Hurt", -300, -60, -300, -60), "shape_edge", Palette.Danger.WithAlpha(0f));

            _stick = UiKit.Fill(_root, "Stick").gameObject.AddComponent<TouchStick>();
            var stick = (RectTransform)_stick.transform;
            stick.anchorMax = new Vector2(0.4f, 0.72f);
            _stick.Build();

            var overlay = UiKit.Fill(_root, "Overlay").gameObject.AddComponent<WorldLabels>();
            overlay.Build(runner, rig);

            BuildMinimap();
            BuildScore();
            BuildCombat();
            BuildVitals();
            BuildPowers();
            BuildRecallAndDefeat();

            Announcer = UiKit.Fill(_root, "Announcer").gameObject.AddComponent<Announcer>();
            Announcer.Build(runner);
            Scoreboard = UiKit.Fill(_root, "Scoreboard").gameObject.AddComponent<Scoreboard>();
            Scoreboard.Build(runner);
            Shop = UiKit.Fill(_root, "Shop").gameObject.AddComponent<ShopPanel>();
            Shop.Build(runner, Buy);
            runner.Happened += React;
        }

        void OnDestroy() { if (_runner != null) _runner.Happened -= React; }

        void BuildMinimap()
        {
            _minimap = UiKit.Box(_root, "Minimap", UiKit.TopLeft, new Vector2(24, -20), new Vector2(PanelWidth, MapHeight + 12f)).gameObject.AddComponent<Minimap>();
            _minimap.Build(_runner);
            _minimap.LookAt = p => _lookAt = p;
            var pill = UiKit.Box(_root, "Bridge Timer", UiKit.TopLeft, new Vector2(24, -280), new Vector2(168, 50));
            UiKit.Picture(pill, "shape_round", Palette.Ink.WithAlpha(0.65f));
            UiKit.Picture(UiKit.Box(pill, "Icon", UiKit.Left, new Vector2(12, 0), Vector2.one * 36), "ui_bridge", Palette.Frost);
            _bridgeTimer = UiKit.Label(UiKit.Fill(pill, "Text", 50, 0, 10, 0), "", 28, Palette.Text);
        }

        void BuildScore()
        {
            var bar = UiKit.Box(_root, "Score", UiKit.Top, new Vector2(0, -12), new Vector2(330, 74));
            UiKit.MakeButton(UiKit.Picture(bar, "shape_round", Palette.Ink.WithAlpha(0.72f), true), () => Scoreboard.Toggle());
            _scoreDawn = UiKit.Label(UiKit.Box(bar, "Dawn", UiKit.Left, new Vector2(20, 0), new Vector2(80, 70)), "0", 46, Palette.Dawn);
            _scoreDusk = UiKit.Label(UiKit.Box(bar, "Dusk", UiKit.Right, new Vector2(-20, 0), new Vector2(80, 70)), "0", 46, Palette.Dusk);
            _clock = UiKit.Label(UiKit.Fill(bar, "Clock"), "00:00", 32, Palette.Text);
            for (int i = 0; i < 10; i++)
            {
                bool dawn = i < 5;
                float x = 200f + (dawn ? 4 - i : i - 5) * 66f;
                var frame = UiKit.Box(_root, "Face", UiKit.Top, new Vector2(dawn ? -x : x, -16), Vector2.one * 60);
                var face = _faces[i] = new Face { Frame = UiKit.Picture(frame, "shape_circle", Palette.Team(dawn ? 0 : 1)) };
                var mask = UiKit.Picture(UiKit.Fill(frame, "Mask", 4, 4, 4, 4), "shape_circle", Color.white);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                face.Picture = UiKit.Picture(UiKit.Fill(mask.transform, "Picture"), null, Color.white);
                face.Timer = UiKit.Label(UiKit.Fill(frame, "Timer"), "", 28, Palette.Text).Outlined();
            }

            var pause = UiKit.Box(_root, "Pause", UiKit.TopRight, new Vector2(-24, -18), Vector2.one * 78);
            UiKit.IconButton(pause, "ui_pause", Palette.Ink.WithAlpha(0.72f), () => PausePressed?.Invoke(), 22);
            var mine = UiKit.Box(_root, "Kda", UiKit.TopRight, new Vector2(-116, -22), new Vector2(210, 50));
            _kda = UiKit.Label(mine, "0 / 0 / 0", 34, Palette.Text, TextAlignmentOptions.Right).Outlined();
            _fps = UiKit.Label(UiKit.Box(_root, "Fps", UiKit.TopRight, new Vector2(-116, -66), new Vector2(210, 32)), "", 24, Palette.Text, TextAlignmentOptions.Right).Outlined();
        }

        void BuildCombat()
        {
            var corner = UiKit.Box(_root, "Combat", UiKit.BottomRight, Vector2.zero, new Vector2(900, 700));
            _attack = Hold(corner, "Attack", new Vector2(-52, 46), 208, "ui_attack", Palette.Ember, 46);
            _attackMinions = Hold(corner, "Attack Minions", new Vector2(-292, 26), 92, "ui_minion", Palette.PanelLight, 22);
            _attackTowers = Hold(corner, "Attack Towers", new Vector2(-30, 292), 92, "ui_tower", Palette.PanelLight, 22);
            Vector2[] spots = { new Vector2(-304, 130), new Vector2(-232, 284), new Vector2(-124, 410) };
            float[] sizes = { 148, 148, 164 };
            _cancel = UiKit.Box(_root, "Cancel", UiKit.Right, new Vector2(-60, 170), Vector2.one * 150);
            _cancelImage = UiKit.Picture(_cancel, "shape_circle", Palette.Danger.WithAlpha(0.55f));
            UiKit.Picture(UiKit.Fill(_cancel, "Icon", 42, 42, 42, 42), "ui_close", Palette.Text);
            _cancel.gameObject.SetActive(false);

            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var root = UiKit.Box(corner, "Skill " + (i + 1), UiKit.BottomRight, spots[i], Vector2.one * sizes[i]);
                var skill = _skills[i] = new Skill { Root = root };
                UiKit.Picture(root, "shape_circle", Palette.Ink.WithAlpha(0.85f), true);
                skill.Icon = UiKit.Picture(UiKit.Fill(root, "Icon", 8, 8, 8, 8), null, Color.white);
                skill.Shade = UiKit.Picture(UiKit.Fill(root, "Shade", 8, 8, 8, 8), "shape_circle", Palette.Ink.WithAlpha(0.72f));
                skill.Shade.type = Image.Type.Filled;
                skill.Shade.fillMethod = Image.FillMethod.Radial360;
                skill.Shade.fillOrigin = (int)Image.Origin360.Top;
                skill.Shade.fillClockwise = false;
                skill.Ring = UiKit.Picture(UiKit.Fill(root, "Ring"), "shape_ring", Palette.Gold);
                skill.Time = UiKit.Label(UiKit.Fill(root, "Time"), "", 50, Palette.Text).Outlined();
                var badge = UiKit.Box(root, "Badge", UiKit.Bottom, new Vector2(0, -10), new Vector2(76, 34));
                UiKit.Picture(badge, "shape_round", Palette.Ink.WithAlpha(0.92f));
                skill.Rank = UiKit.Label(UiKit.Fill(badge, "Text"), "", 22, Palette.Gold);
                skill.Button = root.gameObject.AddComponent<SkillButton>();
                skill.Button.Slot = i;
                skill.Button.CancelArea = _cancel;
                skill.Button.CanPress = () => CanPress(slot);
                skill.Button.Aiming = Aim;
                skill.Button.Released = Release;
            }

            var recall = UiKit.Box(_root, "Recall", UiKit.Bottom, new Vector2(214, 22), Vector2.one * 92);
            UiKit.IconButton(recall, "ui_recall", Palette.PanelLight.WithAlpha(0.9f), Recall, 22);
            var shop = UiKit.Box(_root, "Shop Button", UiKit.TopLeft, new Vector2(204, -280), new Vector2(PanelWidth - 180f, 62));
            UiKit.MakeButton(UiKit.Picture(shop, "shape_button", Palette.PanelLight, true), () => Shop.Toggle());
            UiKit.Picture(UiKit.Box(shop, "Icon", UiKit.Left, new Vector2(18, 3), Vector2.one * 38), "ui_shop", Palette.Text);
            _gold = UiKit.Label(UiKit.Fill(shop, "Gold", 60, 6, 18, 0), "0", 32, Palette.Gold);

            _quickBuy = UiKit.Box(_root, "Quick Buy", UiKit.TopLeft, new Vector2(24, -356), new Vector2(PanelWidth, 92));
            UiKit.MakeButton(UiKit.Picture(_quickBuy, "shape_round", Palette.Panel.WithAlpha(0.94f), true), () => { if (_quickItem >= 0) Buy(_quickItem); });
            UiKit.Picture(UiKit.Fill(_quickBuy, "Outline"), "shape_outline", Palette.Gold.WithAlpha(0.8f));
            _quickIcon = UiKit.Picture(UiKit.Box(_quickBuy, "Icon", UiKit.Left, new Vector2(12, 0), Vector2.one * 68), null, Color.white);
            _quickText = UiKit.Label(UiKit.Fill(_quickBuy, "Text", 94, 0, 16, 0), "", 26, Palette.Text, TextAlignmentOptions.Left);
        }

        HoldButton Hold(RectTransform parent, string name, Vector2 position, float size, string icon, Color color, float inset)
        {
            var rect = UiKit.Box(parent, name, UiKit.BottomRight, position, Vector2.one * size);
            UiKit.Picture(rect, "shape_circle", Palette.Ink.WithAlpha(0.8f), true);
            UiKit.Picture(UiKit.Fill(rect, "Face", 7, 7, 7, 7), "shape_dish", color.WithAlpha(0.95f));
            UiKit.Picture(UiKit.Fill(rect, "Icon", inset, inset, inset, inset), icon, Palette.Text);
            rect.gameObject.AddComponent<PressScale>();
            return rect.gameObject.AddComponent<HoldButton>();
        }

        void BuildVitals()
        {
            var panel = UiKit.Box(_root, "Vitals", UiKit.Bottom, new Vector2(-50, 18), new Vector2(430, 92));
            UiKit.Picture(panel, "shape_round", Palette.Ink.WithAlpha(0.72f));
            var badge = UiKit.Box(panel, "Level", UiKit.Left, new Vector2(-34, 0), Vector2.one * 84);
            UiKit.Picture(badge, "shape_badge", Palette.Ink);
            _xpFill = UiKit.Picture(UiKit.Fill(badge, "Xp", 5, 5, 5, 5), "shape_badge", Palette.Gold);
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Vertical;
            UiKit.Picture(UiKit.Fill(badge, "Inner", 13, 13, 13, 13), "shape_badge", Palette.Panel);
            _levelText = UiKit.Label(UiKit.Fill(badge, "Text"), "1", 36, Palette.Text);
            _hpFill = Bar(panel, 50, 38, Palette.Heal, out _hpText);
            _manaFill = Bar(panel, 14, 28, Palette.Mana, out _manaText);
        }

        /// <summary>A row to the left of the health bar.</summary>
        void BuildPowers()
        {
            for (int i = 0; i < _powers.Length; i++)
            {
                var root = UiKit.Box(_root, "Power", UiKit.Bottom, new Vector2(-356 - i * 76, 30), Vector2.one * 68);
                var power = _powers[i] = new Power { Root = root };
                UiKit.Picture(root, "shape_circle", Palette.Ink.WithAlpha(0.85f));
                power.Ring = UiKit.Picture(UiKit.Fill(root, "Ring"), "shape_ring", Palette.Text);
                power.Ring.type = Image.Type.Filled;
                power.Ring.fillMethod = Image.FillMethod.Radial360;
                power.Ring.fillOrigin = (int)Image.Origin360.Top;
                power.Icon = UiKit.Picture(UiKit.Fill(root, "Icon", 14, 14, 14, 14), null, Color.white);
                power.Time = UiKit.Label(UiKit.Box(root, "Time", UiKit.Bottom, new Vector2(0, -16), new Vector2(68, 28)), "", 24, Palette.Text).Outlined();
                root.gameObject.SetActive(false);
            }
        }

        static bool PowerLook(Buff buff, out string icon, out Color color)
        {
            (icon, color) = buff.Kind switch
            {
                BuffKind.Blessing => ("ui_blessing", Palette.Cinder),
                BuffKind.Might => ("ui_fury", Palette.Ember),
                BuffKind.Speed when buff.Source == MatchSim.RuneSource => ("ui_swift", Palette.Gale),
                BuffKind.Shield when buff.Source == MatchSim.RuneSource => ("ui_ward", Palette.Frost),
                _ => (null, default),
            };
            return icon != null;
        }

        void RefreshPowers(MatchSim sim, Unit player)
        {
            int shown = 0;
            if (player.Alive)
                foreach (var buff in player.Buffs)
                {
                    if (shown == _powers.Length || buff.Until <= sim.Time || !PowerLook(buff, out string icon, out Color color)) continue;
                    Power power = _powers[shown++];
                    float left = buff.Until - sim.Time;
                    if (!power.Root.gameObject.activeSelf || power.Kind != buff.Kind || left > power.Full)
                    {
                        (power.Kind, power.Full) = (buff.Kind, left);
                        power.Icon.sprite = UiKit.Icon(icon);
                        power.Icon.color = Color.Lerp(color, Color.white, 0.35f);
                        power.Ring.color = color;
                        power.Root.gameObject.SetActive(true);
                    }
                    power.Ring.fillAmount = left / power.Full;
                    if (Time.frameCount % 6 == 0 || power.Time.text.Length == 0) power.Time.SetText("{0}", Mathf.CeilToInt(left));
                }
            for (int i = shown; i < _powers.Length; i++) if (_powers[i].Root.gameObject.activeSelf) _powers[i].Root.gameObject.SetActive(false);
        }

        static Image Bar(RectTransform panel, float y, float height, Color color, out TMP_Text text)
        {
            var back = UiKit.Box(panel, "Bar", UiKit.BottomLeft, new Vector2(60, y - 6), new Vector2(354, height));
            UiKit.Picture(back, null, Palette.Ink);
            var fill = UiKit.Picture(UiKit.Fill(back, "Fill", 2, 2, 2, 2), "shape_shade", color);
            fill.sprite = null;
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            text = UiKit.Label(UiKit.Fill(back, "Text"), "", height * 0.72f, Palette.Text);
            return fill;
        }

        void BuildRecallAndDefeat()
        {
            _recallBar = UiKit.Box(_root, "Recall Bar", UiKit.Bottom, new Vector2(0, 150), new Vector2(420, 26));
            UiKit.Picture(_recallBar, "shape_round", Palette.Ink.WithAlpha(0.85f));
            _recallFill = UiKit.Picture(UiKit.Fill(_recallBar, "Fill", 5, 5, 5, 5), null, Palette.Dawn);
            _recallFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _recallText = UiKit.Label(UiKit.Box(_recallBar, "Text", UiKit.Top, new Vector2(0, 40), new Vector2(420, 40)), "Returning to base", 28, Palette.Text);

            _defeat = UiKit.Fill(_root, "Defeat");
            _defeat.SetSiblingIndex(0);
            UiKit.Picture(_defeat, null, new Color(0.10f, 0.08f, 0.20f, 0.42f));
            var box = UiKit.Box(_defeat, "Box", UiKit.Center, new Vector2(0, 150), new Vector2(620, 160));
            UiKit.Label(UiKit.Box(box, "Title", UiKit.Top, Vector2.zero, new Vector2(620, 80)), "You have fallen", 60, Palette.Text, title: true);
            _defeatTime = UiKit.Label(UiKit.Box(box, "Time", UiKit.Bottom, new Vector2(0, 10), new Vector2(620, 60)), "", 34, Palette.TextDim);
        }

        // ---- Match lifetime ----------------------------------------------------------------

        public void Begin()
        {
            _queuedSlot = -1;
            _quickItem = -2;
            _shownGold = _shownSecond = -1;
            _lookAt = null;
            _lastHp = _runner.Player.Hp;
            for (int i = 0; i < 3; i++)
            {
                _skills[i].Icon.sprite = UiKit.Icon($"{_runner.Player.Hero.Id}_{i + 1}");
                _skills[i].ShownRank = _skills[i].ShownSecond = -1;
            }
            for (int i = 0; i < 10; i++)
            {
                _faces[i].Picture.sprite = UiKit.Portrait(_runner.Sim.Heroes[i].Hero.Id);
                _faces[i].Frame.color = _runner.Sim.Heroes[i] == _runner.Player ? Palette.Heal : Palette.Team(i < 5 ? 0 : 1);
            }
            _minimap.Bind();
            Shop.Close();
            Scoreboard.Close();
            Announcer.Clear();
            _cancel.gameObject.SetActive(false);
            _markers.HideAim();
        }

        void Update()
        {
            MatchSim sim = _runner.Sim;
            if (sim == null || _runner.Player == null) return;
            if (!_runner.Paused) SendInput(sim, _runner.Player);
            RefreshVitals(sim, _runner.Player);
            RefreshPowers(sim, _runner.Player);
            RefreshSkills(sim, _runner.Player);
            RefreshScore(sim);
            RefreshBuying(sim, _runner.Player);
            _markers.Refresh(_runner);
            _fps.gameObject.SetActive(SaveData.Current.showFps);
            _fpsFrames++;
            _fpsTime += Time.unscaledDeltaTime;
            if (_fpsTime < 0.5f) return;
            _fps.text = Mathf.RoundToInt(_fpsFrames / _fpsTime) + " FPS";
            _fpsFrames = 0;
            _fpsTime = 0f;
        }

        // ---- Input -------------------------------------------------------------------------

        void SendInput(MatchSim sim, Unit player)
        {
            HeroInput input = player.Input;
            if (sim.Config.Autopilot) { UpdateCamera(player, Vector2.zero); return; }
            Vector2 move = StickOverride ?? _stick.Value;
            bool attack = _attack.Held, minions = _attackMinions.Held, towers = _attackTowers.Held, blocked = Shop.Open;

            var keys = Keyboard.current;
            if (keys != null && !blocked)
            {
                var k = new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
                if (k != Vector2.zero) move = k.normalized;
                attack |= keys.spaceKey.isPressed;
                if (keys.jKey.wasPressedThisFrame) Release(0, Vector2.zero, !CanPress(0));
                if (keys.kKey.wasPressedThisFrame) Release(1, Vector2.zero, !CanPress(1));
                if (keys.lKey.wasPressedThisFrame) Release(2, Vector2.zero, !CanPress(2));
                if (keys.bKey.wasPressedThisFrame) Recall();
            }

            input.Move = player.Alive ? new Vec2(move.x, move.y) : Vec2.Zero;
            input.Attack = attack || minions || towers;
            input.Focus = minions ? AttackFocus.Minions : towers ? AttackFocus.Structures : AttackFocus.Heroes;
            input.HoldPosition = false;

            if (_queuedSlot >= 0)
            {
                // Keep asking for a moment, so a cast pressed during another action still comes out.
                if (player.Cooldowns[_queuedSlot] > 0f || Time.time > _queuedUntil || !player.Alive) _queuedSlot = -1;
                else { input.CastSlot = _queuedSlot; input.Aim = _queuedAim; }
            }

            UpdateCamera(player, move);
        }

        void UpdateCamera(Unit player, Vector2 move)
        {
            _rig.Distance = Mathf.Lerp(25f, 34f, SaveData.Current.cameraDistance);
            Vector3 hero = _runner.PlayerView.Position;
            if (_lookAt.HasValue) { _rig.Lead = _lookAt.Value - hero; return; }
            if (!player.Alive) { _rig.Lead = Vector3.ClampMagnitude(_rig.Lead + new Vector3(move.x, 0f, move.y) * (34f * Time.deltaTime), 150f); return; }
            if (!_aiming) _rig.Lead = new Vector3(move.x, 0f, move.y) * 1.2f;
        }

        bool CanPress(int slot)
        {
            Unit player = _runner.Player;
            if (player == null || !player.Alive || _runner.Paused) return false;
            if (player.AbilityRank(slot) == 0) { Announcer.Hint(slot == 2 ? "Unlocks at level 4" : "Unlocks at level 2"); return false; }
            if (player.Mana < player.Hero.Abilities[slot].ManaCost) { Announcer.Hint("Not enough mana"); return false; }
            if (player.Cooldowns[slot] > 0.4f) { Announcer.Hint("Not ready yet"); return false; }
            return true;
        }

        Vector2 AimOffset(int slot, Vector2 drag)
        {
            AbilityDef ability = _runner.Player.Hero.Abilities[slot];
            float range = Mathf.Max(ability.Range, 1f);
            // Direction-only abilities always aim at full length; placed ones use the drag distance.
            bool placed = ability.Kind == AbilityKind.Area || ability.Kind == AbilityKind.Dash;
            return drag == Vector2.zero ? Vector2.zero : placed ? drag * range : drag.normalized * range;
        }

        void Aim(int slot, Vector2 drag, bool cancelling)
        {
            Unit player = _runner.Player;
            if (player == null || _runner.Sim == null) return;
            _aiming = true;
            AbilityDef ability = player.Hero.Abilities[slot];
            Vector2 aim = AimOffset(slot, drag);
            _cancel.gameObject.SetActive(true);
            _cancelImage.color = Palette.Danger.WithAlpha(cancelling ? 0.95f : 0.45f);
            _rig.Lead = ability.IsAimed ? Vector3.ClampMagnitude(new Vector3(aim.x, 0f, aim.y) * 0.35f, 6f) : Vector3.zero;
            if (aim == Vector2.zero)
            {
                Unit target = ability.IsAimed ? _runner.Sim.PickTarget(player, ability.Range, AttackFocus.Heroes) : null;
                aim = target != null && !target.IsStructure
                    ? new Vector2(target.Position.X - player.Position.X, target.Position.Y - player.Position.Y)
                    : new Vector2(player.Facing.X, player.Facing.Y) * (ability.Range * (ability.Kind == AbilityKind.Area ? 0.6f : 1f));
            }
            _markers.ShowAim(_runner.PlayerView.Position, ability, aim, cancelling, _runner.Sim.Nav);
        }

        void Release(int slot, Vector2 drag, bool cancelled)
        {
            _aiming = false;
            _cancel.gameObject.SetActive(false);
            _markers.HideAim();
            if (cancelled || _runner.Player == null) return;
            if (_runner.Player.Hero.Abilities[slot].Kind == AbilityKind.Pounce && !HasHeroInRange(_runner.Player.Hero.Abilities[slot].Range)) { Announcer.Hint("No enemy hero in range"); return; }
            Vector2 aim = AimOffset(slot, drag);
            _queuedSlot = slot;
            _queuedAim = new Vec2(aim.x, aim.y);
            _queuedUntil = Time.time + 0.6f;
        }

        bool HasHeroInRange(float range)
        {
            Unit player = _runner.Player;
            foreach (var hero in _runner.Sim.Heroes)
                if (hero.Alive && hero.Team != player.Team && hero.VisibleTo[player.Team] && Vec2.Distance(hero.Position, player.Position) <= range) return true;
            return false;
        }

        /// <summary>Casts as if the button had been dragged and released. Used by automated checks.</summary>
        public void CastFromCode(int slot, Vector2 drag) { if (CanPress(slot)) Release(slot, drag, false); }

        void Recall() { if (_runner.Player != null && _runner.Player.Alive) _runner.Player.Input.Recall = true; }

        void Buy(int item)
        {
            if (_runner.Player == null || _runner.Sim == null) return;
            if (_runner.Sim.CanBuy(_runner.Player, item)) _runner.Player.Input.BuyItem = item;
            else Announcer.Hint("Not enough gold");
        }

        // ---- Display -----------------------------------------------------------------------

        void RefreshVitals(MatchSim sim, Unit player)
        {
            _hpFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(player.HpFraction), 1f, 1f);
            _manaFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(player.Mana / player.Stats.Mana), 1f, 1f);
            _xpFill.fillAmount = player.Level >= Catalog.MaxLevel ? 1f : player.Xp / Catalog.XpToNext(player.Level);
            if (Time.frameCount % 6 == 0)
            {
                _hpText.SetText("{0} / {1}", Mathf.CeilToInt(Mathf.Max(0f, player.Hp)), Mathf.RoundToInt(player.Stats.Health));
                _manaText.SetText("{0} / {1}", Mathf.FloorToInt(player.Mana), Mathf.RoundToInt(player.Stats.Mana));
                _levelText.SetText("{0}", player.Level);
                _kda.SetText("{0} / {1} / {2}", player.Kills, player.Deaths, player.Assists);
            }

            // Red edges flare on damage and stay faintly lit at low health.
            float lost = Mathf.Max(0f, _lastHp - player.Hp) / Mathf.Max(1f, player.Stats.Health);
            _lastHp = player.Hp;
            float floor = player.Alive && player.HpFraction < 0.3f ? 0.35f + 0.15f * Mathf.Sin(Time.time * 6f) : 0f;
            float glow = lost > 0f ? Mathf.Max(floor, Mathf.Min(0.6f, _hurt.color.a + lost * 2f)) : Mathf.MoveTowards(_hurt.color.a, floor, Time.deltaTime * 1.5f);
            _hurt.color = Palette.Danger.WithAlpha(glow);

            bool recalling = player.Alive && player.RecallLeft > 0f;
            _recallBar.gameObject.SetActive(recalling);
            if (recalling) _recallFill.rectTransform.localScale = new Vector3(1f - player.RecallLeft / 5f, 1f, 1f);
            _defeat.gameObject.SetActive(!player.Alive && sim.Winner < 0);
            if (!player.Alive) _defeatTime.SetText("Back in {0} s · move the stick to look around", Mathf.CeilToInt(Mathf.Max(0f, player.RespawnAt - sim.Time)));
        }

        /// <summary>One dot per rank, gold when reached.</summary>
        static string Pips(int rank, int most) => new string('•', rank) + "<color=#6A5F92>" + new string('•', most - rank) + "</color>";

        void RefreshSkills(MatchSim sim, Unit player)
        {
            for (int i = 0; i < 3; i++)
            {
                Skill s = _skills[i];
                AbilityDef ability = player.Hero.Abilities[i];
                int rank = player.AbilityRank(i);
                float left = player.Cooldowns[i];
                bool ready = rank > 0 && left <= 0f && player.Mana >= ability.ManaCost && player.Alive;
                float full = rank > 0 ? ability.CooldownAt(rank) * (1f - Mathf.Min(0.4f, player.Stats.Haste)) : 1f;
                s.Shade.fillAmount = rank == 0 ? 1f : Mathf.Clamp01(left / full);
                s.Icon.color = ready ? Color.white : rank > 0 && left <= 0f ? new Color(0.45f, 0.5f, 0.85f) : new Color(0.6f, 0.6f, 0.65f);
                s.Ring.color = (i == 2 ? Palette.Gold : Palette.Text).WithAlpha(ready ? 0.95f : 0.25f);
                int second = Mathf.CeilToInt(left);
                if (second != s.ShownSecond) { s.ShownSecond = second; s.Time.text = second > 0 ? second.ToString() : ""; }
                if (rank != s.ShownRank) { s.ShownRank = rank; s.Rank.text = rank == 0 ? "Lv " + (i == 2 ? 4 : 2) : Pips(rank, i == 2 ? 3 : 4); }
                if (ready && !s.WasReady && rank > 0) s.Root.localScale = Vector3.one * 1.14f;
                s.WasReady = ready;
                s.Root.localScale = Vector3.MoveTowards(s.Root.localScale, Vector3.one * (s.Button.Active ? 0.92f : 1f), Time.unscaledDeltaTime * 0.9f);
                if (s.Button.Active && !player.Alive) { s.Button.enabled = false; s.Button.enabled = true; }
                else if (s.Button.Active) s.Button.Repeat(_cancelImage.color.a > 0.7f);
            }
        }

        void RefreshScore(MatchSim sim)
        {
            int second = Mathf.FloorToInt(sim.Time);
            if (second == _shownSecond) return;
            _shownSecond = second;
            _clock.text = UiKit.Clock(sim.Time);
            _scoreDawn.SetText("{0}", sim.TeamKills[0]);
            _scoreDusk.SetText("{0}", sim.TeamKills[1]);
            float shift = sim.NextShiftAt - sim.Time;
            _bridgeTimer.text = UiKit.Clock(shift);
            _bridgeTimer.color = shift < MatchSim.ShiftWarning ? Palette.Ember : Palette.Text;
            for (int i = 0; i < 10; i++)
            {
                Unit hero = sim.Heroes[i];
                _faces[i].Picture.color = hero.Alive ? Color.white : new Color(0.32f, 0.32f, 0.38f);
                _faces[i].Timer.text = hero.Alive ? "" : Mathf.CeilToInt(Mathf.Max(0f, hero.RespawnAt - sim.Time)).ToString();
            }
        }

        void RefreshBuying(MatchSim sim, Unit player)
        {
            int gold = Mathf.FloorToInt(player.Gold);
            if (gold != _shownGold) { _shownGold = gold; _gold.SetText("{0}", gold); }
            int item = sim.RecommendedItem(player);
            if (item >= 0 && !sim.CanBuy(player, item)) item = -1;
            if (item == _quickItem) return;
            _quickItem = item;
            _quickBuy.gameObject.SetActive(item >= 0);
            if (item < 0) return;
            _quickIcon.sprite = UiKit.Icon("item_" + Catalog.Items[item].Id);
            _quickText.text = $"Buy {Catalog.Items[item].Name}\n<size=22><color=#FFD35A>{Catalog.Items[item].Cost} gold</color></size>";
        }

        void React(SimEvent e)
        {
            if (_runner.Player == null) return;
            if (e.Type == SimEventType.Buy && e.Source == _runner.Player.Id) { Sfx.Ui("buy"); Shop.Refresh(); }
            if (e.Type == SimEventType.Respawn && e.Source == _runner.Player.Id) _rig.Lead = Vector3.zero;
        }
    }
}
