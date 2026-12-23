using System;
using System.Collections.Generic;
using System.Text;
using Emberveil.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>All items, with the suggested build on top. Items can be bought anywhere.</summary>
    public sealed class ShopPanel : MonoBehaviour
    {
        MatchRunner _runner;
        Action<int> _buy;
        RectTransform _panel;
        readonly Image[] _frames = new Image[19];
        readonly Image[] _owned = new Image[Catalog.ItemSlots], _suggested = new Image[Catalog.ItemSlots];
        TMP_Text _name, _stats, _price, _gold;
        Image _icon;
        int _selected;

        public bool Open => gameObject.activeSelf;

        public void Build(MatchRunner runner, Action<int> buy)
        {
            _runner = runner;
            _buy = buy;
            var shade = UiKit.Picture((RectTransform)transform, null, new Color(0.08f, 0.06f, 0.16f, 0.6f), true);
            shade.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            _panel = UiKit.Panel(UiKit.Box(transform, "Panel", UiKit.Center, new Vector2(0, -10), new Vector2(1420, 880)), Palette.Panel);
            UiKit.Label(UiKit.Box(_panel, "Title", UiKit.TopLeft, new Vector2(44, -26), new Vector2(300, 70)), "Shop", 56, Palette.Text, TextAlignmentOptions.Left, true);
            UiKit.Picture(UiKit.Box(_panel, "Coin", UiKit.TopRight, new Vector2(-300, -38), Vector2.one * 44), "ui_coin", Palette.Gold);
            _gold = UiKit.Label(UiKit.Box(_panel, "Gold", UiKit.TopRight, new Vector2(-130, -32), new Vector2(160, 56)), "0", 42, Palette.Gold, TextAlignmentOptions.Left);
            UiKit.IconButton(UiKit.Box(_panel, "Close", UiKit.TopRight, new Vector2(-26, -26), Vector2.one * 72), "ui_close", Palette.PanelLight, Close, 22);

            UiKit.Label(UiKit.Box(_panel, "Suggested", UiKit.TopLeft, new Vector2(44, -112), new Vector2(400, 40)), "Suggested for this hero", 28, Palette.TextDim, TextAlignmentOptions.Left);
            for (int i = 0; i < Catalog.ItemSlots; i++)
            {
                var cell = UiKit.Box(_panel, "Suggestion", UiKit.TopLeft, new Vector2(44 + i * 116, -156), Vector2.one * 100);
                _suggested[i] = UiKit.Picture(cell, null, Color.white, true);
                int index = i;
                UiKit.MakeButton(_suggested[i], () => Select(Catalog.ItemIndex(_runner.Player.Hero.Build[index])));
            }
            UiKit.Label(UiKit.Box(_panel, "All", UiKit.TopLeft, new Vector2(44, -276), new Vector2(400, 40)), "All items", 28, Palette.TextDim, TextAlignmentOptions.Left);
            for (int i = 0; i < Catalog.Items.Length; i++)
            {
                int item = i;
                var cell = UiKit.Box(_panel, Catalog.Items[i].Name, UiKit.TopLeft, new Vector2(44 + i % 7 * 116, -320 - i / 7 * 136), Vector2.one * 100);
                UiKit.MakeButton(UiKit.Picture(cell, "item_" + Catalog.Items[i].Id, Color.white, true), () => Select(item));
                _frames[i] = UiKit.Picture(UiKit.Fill(cell, "Frame", -6, -6, -6, -6), "shape_outline", Palette.Gold);
                UiKit.Label(UiKit.Box(cell, "Cost", UiKit.Bottom, new Vector2(0, -30), new Vector2(110, 28)), Catalog.Items[i].Cost.ToString(), 24, Palette.Gold);
            }

            UiKit.Label(UiKit.Box(_panel, "Yours", UiKit.BottomLeft, new Vector2(44, 48), new Vector2(150, 40)), "Yours", 28, Palette.TextDim, TextAlignmentOptions.Left);
            for (int i = 0; i < Catalog.ItemSlots; i++)
            {
                var cell = UiKit.Box(_panel, "Owned", UiKit.BottomLeft, new Vector2(150 + i * 94, 26), Vector2.one * 82);
                UiKit.Picture(cell, "shape_round", Palette.Ink.WithAlpha(0.6f));
                _owned[i] = UiKit.Picture(UiKit.Fill(cell, "Icon", 3, 3, 3, 3), null, Color.white);
            }

            var detail = UiKit.Panel(UiKit.Box(_panel, "Detail", UiKit.BottomRight, new Vector2(-36, 36), new Vector2(480, 710)), Palette.Ink.WithAlpha(0.7f), 0.1f);
            _icon = UiKit.Picture(UiKit.Box(detail, "Icon", UiKit.Top, new Vector2(0, -34), Vector2.one * 160), null, Color.white);
            _name = UiKit.Label(UiKit.Box(detail, "Name", UiKit.Top, new Vector2(0, -208), new Vector2(460, 60)), "", 42, Palette.Text);
            _stats = UiKit.Label(UiKit.Box(detail, "Stats", UiKit.Top, new Vector2(0, -280), new Vector2(400, 260)), "", 32, Palette.Text, TextAlignmentOptions.Top);
            _stats.lineSpacing = 12f;
            var buyButton = UiKit.TextButton(UiKit.Box(detail, "Buy", UiKit.Bottom, new Vector2(0, 32), new Vector2(400, 104)), "Buy", Palette.Ember, () => _buy(_selected), 40);
            _price = buyButton.GetComponentInChildren<TMP_Text>();
            Close();
        }

        public void Toggle() { if (Open) Close(); else Show(); }
        public void Close() => gameObject.SetActive(false);

        public void Show()
        {
            gameObject.SetActive(true);
            int suggested = _runner.Sim.RecommendedItem(_runner.Player);
            Select(suggested >= 0 ? suggested : _selected);
        }

        void Select(int item) { _selected = item; Refresh(); }

        void Update() { if (_runner.Player != null) _gold.SetText("{0}", Mathf.FloorToInt(_runner.Player.Gold)); else Close(); }

        public void Refresh()
        {
            if (!Open || _runner.Player == null) return;
            Unit hero = _runner.Player;
            for (int i = 0; i < _frames.Length; i++)
            {
                _frames[i].color = i == _selected ? Palette.Gold : Color.clear;
                _frames[i].transform.parent.GetComponent<Image>().color = hero.Items.Contains(i) ? new Color(0.5f, 0.5f, 0.55f) : Color.white;
            }
            for (int i = 0; i < Catalog.ItemSlots; i++)
            {
                _owned[i].enabled = i < hero.Items.Count;
                if (i < hero.Items.Count) _owned[i].sprite = UiKit.Icon("item_" + Catalog.Items[hero.Items[i]].Id);
                _suggested[i].sprite = UiKit.Icon("item_" + hero.Hero.Build[i]);
                _suggested[i].color = hero.Items.Contains(Catalog.ItemIndex(hero.Hero.Build[i])) ? new Color(0.5f, 0.5f, 0.55f) : Color.white;
            }
            ItemDef item = Catalog.Items[_selected];
            _icon.sprite = UiKit.Icon("item_" + item.Id);
            _name.text = item.Name;
            _stats.text = Describe(item.Stats);
            _price.text = hero.Items.Contains(_selected) ? "Owned" : "Buy · " + item.Cost;
        }

        public static string Describe(Stats s)
        {
            var text = new StringBuilder();
            void Line(float value, string name, bool percent = false)
            {
                if (value == 0f) return;
                text.Append("<color=#7BE07A>+").Append(percent ? Mathf.RoundToInt(value * 100f) + "%" : value < 5f ? value.ToString("0.#") : Mathf.RoundToInt(value).ToString()).Append("</color>  ").Append(name).Append('\n');
            }
            Line(s.Attack, "Attack"); Line(s.Power, "Magic power"); Line(s.AttackSpeed, "Attack speed", true); Line(s.Crit, "Critical chance", true);
            Line(s.LifeSteal, "Life steal", true); Line(s.Health, "Health"); Line(s.HealthRegen, "Health per second"); Line(s.Armor, "Armour"); Line(s.Resist, "Magic resistance");
            Line(s.Mana, "Mana"); Line(s.ManaRegen, "Mana per second"); Line(s.Haste, "Faster cooldowns", true); Line(s.MoveSpeed, "Move speed");
            return text.ToString();
        }
    }

    /// <summary>Both teams side by side. Also used on the results screen.</summary>
    public sealed class Scoreboard : MonoBehaviour
    {
        sealed class Row { public Image Back, Face; public TMP_Text Name, Level, Kda, Gold, Damage; public readonly Image[] Items = new Image[Catalog.ItemSlots]; }

        MatchRunner _runner;
        readonly Row[] _rows = new Row[10];
        float _nextRefresh;

        public bool Open => gameObject.activeSelf;

        public void Build(MatchRunner runner)
        {
            _runner = runner;
            var shade = UiKit.Picture((RectTransform)transform, null, new Color(0.08f, 0.06f, 0.16f, 0.45f), true);
            shade.gameObject.AddComponent<Button>().onClick.AddListener(Close);
            BuildTable(UiKit.Box(transform, "Table", UiKit.Center, new Vector2(0, -20), new Vector2(1640, 660)));
            Close();
        }

        public void BuildTable(RectTransform table, MatchRunner runner = null)
        {
            if (runner != null) _runner = runner;
            UiKit.Panel(table, Palette.Panel.WithAlpha(0.96f));
            for (int i = 0; i < 10; i++)
            {
                bool dawn = i < 5;
                var root = UiKit.Box(table, "Row", UiKit.TopLeft, new Vector2(dawn ? 24 : 828, -70 - i % 5 * 114), new Vector2(788, 104));
                var row = _rows[i] = new Row { Back = UiKit.Picture(root, "shape_round", Palette.Ink.WithAlpha(0.5f)) };
                row.Face = UiKit.Picture(UiKit.Box(root, "Face", UiKit.Left, new Vector2(12, 0), Vector2.one * 80), null, Color.white);
                var badge = UiKit.Box(root, "Level", UiKit.BottomLeft, new Vector2(66, 4), Vector2.one * 38);
                UiKit.Picture(badge, "shape_badge", Palette.Ink);
                row.Level = UiKit.Label(UiKit.Fill(badge, "Text"), "", 22, Palette.Gold);
                row.Name = UiKit.Label(UiKit.Box(root, "Name", UiKit.TopLeft, new Vector2(116, -10), new Vector2(260, 40)), "", 30, Palette.Text, TextAlignmentOptions.Left);
                for (int k = 0; k < Catalog.ItemSlots; k++)
                    row.Items[k] = UiKit.Picture(UiKit.Box(root, "Item", UiKit.BottomLeft, new Vector2(116 + k * 46, 10), Vector2.one * 42), null, Color.white);
                row.Kda = UiKit.Label(UiKit.Box(root, "Kda", UiKit.Left, new Vector2(410, 0), new Vector2(150, 50)), "", 30, Palette.Text);
                row.Gold = UiKit.Label(UiKit.Box(root, "Gold", UiKit.Left, new Vector2(566, 0), new Vector2(100, 50)), "", 28, Palette.Gold);
                row.Damage = UiKit.Label(UiKit.Box(root, "Damage", UiKit.Left, new Vector2(670, 0), new Vector2(106, 50)), "", 28, Palette.Ember);
            }
            foreach (int side in new[] { 0, 1 })
            {
                float x = side == 0 ? 24 : 828;
                UiKit.Label(UiKit.Box(table, "Team", UiKit.TopLeft, new Vector2(x + 12, -18), new Vector2(300, 44)), side == 0 ? "Dawn" : "Dusk", 34, Palette.Team(side), TextAlignmentOptions.Left, true);
                UiKit.Label(UiKit.Box(table, "K", UiKit.TopLeft, new Vector2(x + 410, -22), new Vector2(150, 40)), "K / D / A", 24, Palette.TextDim);
                UiKit.Label(UiKit.Box(table, "G", UiKit.TopLeft, new Vector2(x + 566, -22), new Vector2(100, 40)), "Gold", 24, Palette.TextDim);
                UiKit.Label(UiKit.Box(table, "D", UiKit.TopLeft, new Vector2(x + 670, -22), new Vector2(106, 40)), "Damage", 24, Palette.TextDim);
            }
        }

        public void Toggle() => gameObject.SetActive(!Open);
        public void Close() => gameObject.SetActive(false);
        void OnEnable() => _nextRefresh = 0f;

        void Update()
        {
            if (_runner == null || _runner.Sim == null || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.5f;
            for (int i = 0; i < 10; i++)
            {
                Unit hero = _runner.Sim.Heroes[i];
                Row row = _rows[i];
                bool me = hero == _runner.Player;
                row.Back.color = me ? Palette.PanelLight : Palette.Ink.WithAlpha(0.5f);
                row.Face.sprite = UiKit.Portrait(hero.Hero.Id);
                row.Face.color = hero.Alive || _runner.Sim.Winner >= 0 ? Color.white : new Color(0.35f, 0.35f, 0.4f);
                row.Name.text = me ? hero.Hero.Name + " (you)" : hero.Hero.Name;
                row.Name.color = me ? Palette.Heal : Palette.Text;
                row.Level.text = hero.Level.ToString();
                row.Kda.text = $"{hero.Kills} / {hero.Deaths} / {hero.Assists}";
                row.Gold.text = Short(hero.TotalGold);
                row.Damage.text = Short(hero.DamageToHeroes);
                for (int k = 0; k < row.Items.Length; k++)
                {
                    row.Items[k].enabled = k < hero.Items.Count;
                    if (k < hero.Items.Count) row.Items[k].sprite = UiKit.Icon("item_" + Catalog.Items[hero.Items[k]].Id);
                }
            }
        }

        static string Short(float value) => value < 1000f ? Mathf.RoundToInt(value).ToString() : (value / 1000f).ToString("0.0") + "k";
    }
}
