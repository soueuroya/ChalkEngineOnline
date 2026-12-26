using System;
using System.Collections.Generic;

namespace ChalkEngine.Core
{
    // Weak bridges, abandoned carts and barricades.
    public sealed partial class RunSession
    {
        private const int BridgeDamage = 1;

        private readonly Dictionary<int, PlaceState> places = new Dictionary<int, PlaceState>();
        private readonly Dictionary<int, int> knownPlaces = new Dictionary<int, int>();

        public IReadOnlyCollection<PlaceState> Places => places.Values;

        /// <summary>It was used, or it broke.</summary>
        public event Action<PlaceState> PlaceChanged;

        public PlaceState FindPlace(int id) => places.TryGetValue(id, out var place) ? place : null;

        /// <summary>As fast as the train may cross a bridge that nobody has braced.</summary>
        public float BridgeSpeed => Train.SpeedAt(1) + 0.05f;

        /// <summary>The first bridge that would not carry the train at full speed and that it has not left behind yet, or null.</summary>
        public PlaceState NextWeakBridge()
        {
            PlaceState next = null;
            foreach (var place in places.Values)
                if (place.Definition.kind == PlaceKind.Bridge && place.Stage == PlaceStage.New && place.End > Train.RearX
                    && (next == null || place.X < next.X)) next = place;
            return next;
        }

        /// <param name="option">1 takes a wreck apart, 0 is everything else.</param>
        public ActionResult CanUse(PlayerState player, PlaceState place, int option)
        {
            if (IsOver || player.IsErased || place == null || place.Stage != PlaceStage.New) return ActionResult.Fail(null);
            var kind = place.Definition;
            if (option < 0 || option > (kind.kind == PlaceKind.Wreck ? 1 : 0) || Eraser.X >= place.X) return ActionResult.Fail(null);
            // The train has to get through first.
            if (kind.kind == PlaceKind.Barricade && Train.RearX < place.X + 0.5f) return ActionResult.Fail("Only once the train is through");
            if (IsBehindEngine(place.X)) return ActionResult.Fail(null);
            var allowed = CanWork(player, ActionKind.RepairTrack);
            if (!allowed.Success || option == 1) return allowed;
            if (place.Cart != null && Train.HasCart(place.Cart)) return ActionResult.Fail("You have one of these already");
            if (!CanAfford(player, kind.price)) return ActionResult.Fail("Needs " + Describe(kind.price));
            return place.Cart != null && EraserGap < place.Cart.length + CouplingGap
                ? ActionResult.Fail("The eraser is too close to hang it on") : ActionResult.Ok();
        }

        private ActionResult TryUse(PlayerState player, PlaceState place, int option)
        {
            var kind = place.Definition;
            if (option == 1)
            {
                player.SpendEnergy(EnergyCost(player, ActionKind.RepairTrack));
                foreach (var spoil in kind.spoils)
                    for (int i = 0; i < spoil.amount; i++)
                        Toss(new ResourceAmount(spoil.resource, 1), place.X, 1f, lootRandom.Range(-1.2f, 1.2f), lootRandom.Range(2.4f, 3.4f), false);
                Change(place, PlaceStage.Spent);
                return ActionResult.Ok("Taken apart");
            }
            Pay(player, ActionKind.RepairTrack, kind.price);
            Change(place, PlaceStage.Used);
            if (place.Cart != null) Couple(place.Cart);
            return ActionResult.Ok(kind.kind switch
            {
                PlaceKind.Bridge => "The bridge holds. Full speed ahead!",
                PlaceKind.Wreck => $"{place.Cart.displayName} added to the train!",
                _ => $"That will stop the eraser for {kind.holdSeconds:0} seconds"
            });
        }

        private void TickPlaces()
        {
            foreach (var place in new List<PlaceState>(places.Values))
            {
                var kind = place.Definition;
                if (kind.kind == PlaceKind.Bridge && place.Stage == PlaceStage.New && Train.FrontX > place.Start && Train.RearX < place.End
                    && Train.Speed > BridgeSpeed)
                {
                    Train.TakeDamage(BridgeDamage);
                    Change(place, PlaceStage.Spent);
                }
                if (kind.kind == PlaceKind.Barricade && place.Stage == PlaceStage.Used && Eraser.IsActive && Eraser.X >= place.X)
                {
                    Eraser.Hold(place.X, kind.holdSeconds);
                    Change(place, PlaceStage.Spent);
                }
            }
        }

        private void Change(PlaceState place, PlaceStage stage)
        {
            place.Stage = stage;
            PlaceChanged?.Invoke(place);
        }

        /// <summary>The host's word on a place.</summary>
        public void ApplyPlace(int id, int stage)
        {
            knownPlaces[id] = stage;
            var place = FindPlace(id);
            if (place != null && (int)place.Stage != stage) Change(place, (PlaceStage)stage);
        }

        private void AddPlace(SegmentPlan plan)
        {
            if (plan.Place == null) return;
            var place = new PlaceState(plan.Index, plan.Place, plan.PlaceX, plan.PlaceCart);
            if (knownPlaces.TryGetValue(plan.Index, out int stage)) place.Stage = (PlaceStage)stage;
            places[plan.Index] = place;
        }
    }
}
