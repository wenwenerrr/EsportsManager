using EsportsManager.Avatars;
using EsportsManager.Leagues;
using EsportsManager.Players;

namespace EsportsManager.Session
{
    /// <summary>Why a surgery cannot be done (design/gdd/appearance.md 3.3).</summary>
    public enum SurgeryError
    {
        /// <summary>Allowed.</summary>
        None,
        /// <summary>No appearance config loaded.</summary>
        NoConfig,
        /// <summary>The player is not on the player's roster.</summary>
        NotOwnPlayer,
        /// <summary>The target equals the current appearance.</summary>
        NoChange,
        /// <summary>A surgical procedure for a player under surgery.min_age.</summary>
        Minor,
        /// <summary>Funds below the total price.</summary>
        NotEnoughFunds,
        /// <summary>The target changes a slot that cannot change (skin tone).</summary>
        LockedSlot,
        /// <summary>The transfer window is open.</summary>
        InTransferWindow,
    }

    /// <summary>Why the kit cannot be changed (design/gdd/appearance.md 3.4).</summary>
    public enum KitError
    {
        /// <summary>Allowed.</summary>
        None,
        /// <summary>No appearance config or no player club.</summary>
        NoClub,
        /// <summary>The kit is unchanged.</summary>
        NoChange,
        /// <summary>Already designed once; later changes only in the transfer window.</summary>
        OutsideWindow,
        /// <summary>Funds below the fee.</summary>
        NotEnoughFunds,
    }

    /// <summary>Appearance, surgery and kit commands (design/gdd/appearance.md). The UI reads and requests; rules live here.</summary>
    public sealed partial class GameSession
    {
        private AvatarRenderer _renderer;
        private int _surgeries;

        /// <summary>Appearance rules, or null when no appearance config was loaded (portraits are then hidden).</summary>
        public AppearanceRules Appearances { get; private set; }

        /// <summary>Loads the appearance config (bootstrap; optional).</summary>
        public void SetAppearanceConfig(AppearanceConfig config)
        {
            Appearances = config == null ? null : new AppearanceRules(config);
            _renderer = config == null ? null : new AvatarRenderer(config);
        }

        /// <summary>
        /// The player's appearance, generated on first use to match his looks (F2, keyed by player id). Generation never changes
        /// Looks or any other number.
        /// </summary>
        public Appearance AppearanceOf(Player p)
        {
            if (p.Appearance == null && Appearances != null)
            {
                IRandomSource rng = World != null ? (IRandomSource)World.Keys.Stream("look", p.Id) : new SeededRandomSource(unchecked((int)(p.Id * 7919 + 17)));
                p.Appearance = Appearances.Generate(p.Looks, rng);
            }
            return p.Appearance;
        }

        /// <summary>The club's kit; an AI club (or a player club that never designed one) gets a random kit keyed by club id.</summary>
        public Kit KitOf(Club c)
        {
            if (c == null) return Kit.FreeAgent();
            if (c.Kit == null && Appearances != null) c.Kit = Appearances.RandomKit(World.Keys.Stream("kit", c.Id));
            return c.Kit ?? Kit.FreeAgent();
        }

        /// <summary>The kit a player wears: his club's, or the free agents' grey tee.</summary>
        public Kit KitOfPlayer(Player p)
        {
            if (World != null)
                foreach (var c in World.Clubs) if (c.Team.IsRostered(p)) return KitOf(c);
            return Kit.FreeAgent();
        }

        /// <summary>Renders a portrait (row 0 = top), or null without an appearance config.</summary>
        public UnityEngine.Color32[] RenderPortrait(Appearance a, Kit kit) => _renderer?.Render(a, kit);

        /// <summary>Renders a player's portrait in his club's kit, or null without an appearance config.</summary>
        public UnityEngine.Color32[] RenderPortrait(Player p) => Appearances == null ? null : _renderer.Render(AppearanceOf(p), KitOfPlayer(p));

        /// <summary>Any player of the league (every roster, then the free agents) by id, or null.</summary>
        public Player FindPlayer(long id)
        {
            if (World == null) return RosterPlayer(id);
            foreach (var c in World.Clubs) foreach (var p in c.Team.Roster) if (p.Id == id) return p;
            foreach (var p in World.FreeAgents) if (p.Id == id) return p;
            return null;
        }

        /// <summary>A player of the player's roster by id, or null.</summary>
        public Player RosterPlayer(long id)
        {
            if (Team == null) return null;
            foreach (var p in Team.Roster) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Checks a surgery and returns its quote (null when it cannot even be quoted).</summary>
        public SurgeryError CheckSurgery(long playerId, Appearance target, out SurgeryQuote quote)
        {
            quote = null;
            if (Appearances == null) return SurgeryError.NoConfig;
            var p = RosterPlayer(playerId);
            if (p == null) return SurgeryError.NotOwnPlayer;
            if (InTransferWindow) return SurgeryError.InTransferWindow;
            var from = AppearanceOf(p);
            try { quote = Appearances.Quote(from, target); }
            catch (System.ArgumentException) { return SurgeryError.LockedSlot; }
            if (quote.Lines.Count == 0) return SurgeryError.NoChange;
            if (quote.AnySurgical && p.Age < Appearances.Config.surgery.min_age) return SurgeryError.Minor;
            if (Team.Funds < quote.Total) return SurgeryError.NotEnoughFunds;
            return SurgeryError.None;
        }

        /// <summary>
        /// Performs a surgery (F3, F4): pays the total, rolls each surgical procedure (key "surgery", year, segment, player,
        /// count) and updates appearance and looks. Returns null with the reason when not allowed.
        /// </summary>
        public SurgeryResult PerformSurgery(long playerId, Appearance target, out SurgeryError error)
        {
            error = CheckSurgery(playerId, target, out var quote);
            if (error != SurgeryError.None) return null;
            var p = RosterPlayer(playerId);
            int n = _surgeries++;
            IRandomSource rng = World != null
                ? (IRandomSource)World.Keys.Stream("surgery", World.Year, Season?.SegmentIndexInYear ?? 0, p.Id, n)
                : new SeededRandomSource(unchecked(Seed * 31 + n));
            var result = Appearances.Perform(p, AppearanceOf(p), target, rng);
            Team.Funds -= quote.Total;
            return result;
        }

        /// <summary>Fee of the next kit change: 0 for the first design, else kit_change_fee.</summary>
        public long KitChangeFee => PlayerClub == null || Appearances == null || !PlayerClub.KitCustomized ? 0 : Appearances.Config.kit_change_fee;

        /// <summary>Checks a kit change for the player club.</summary>
        public KitError CheckKitChange(Kit kit)
        {
            if (Appearances == null || PlayerClub == null) return KitError.NoClub;
            if (KitOf(PlayerClub).SameAs(kit)) return KitError.NoChange;
            if (PlayerClub.KitCustomized && !InTransferWindow) return KitError.OutsideWindow;
            if (Team.Funds < KitChangeFee) return KitError.NotEnoughFunds;
            return KitError.None;
        }

        /// <summary>Changes the player club's kit and pays <see cref="KitChangeFee"/>.</summary>
        public KitError ChangeKit(Kit kit)
        {
            var e = CheckKitChange(kit);
            if (e != KitError.None) return e;
            Team.Funds -= KitChangeFee;
            PlayerClub.Kit = kit.Clone();
            PlayerClub.KitCustomized = true;
            return KitError.None;
        }
    }
}
