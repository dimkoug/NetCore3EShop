namespace ShopProject.Domain.Promotions;

/// <summary>
/// Decides which offers a cart gets. In this order: discounts on products, one discount on the whole cart, one on
/// delivery, gifts, cashback. Each step counts with the amount that is left after the previous one.
/// <para>
/// A single piece in the cart gets at most one product discount. Of offers that compete, the one that saves the most
/// goes first; this is easy to explain and never far from the best combination, but not always exactly it.
/// </para>
/// </summary>
public static class OfferEngine
{
    /// <summary>A birthday offer is valid for this many days, starting on the birthday.</summary>
    public const int BirthdayDays = 7;

    public static Quote Price(PricingRequest request, IEnumerable<Offer> offers) => new Calculation(request, offers).Run();

    /// <summary>One piece of a product. Pieces are what offers compete for.</summary>
    private sealed class Piece(PricedProduct product)
    {
        public PricedProduct Product => product;
        public decimal Price => product.Price;
        public bool Taken { get; set; }
    }

    /// <summary>What an offer could take off, and the pieces it would need for that.</summary>
    private sealed record Proposal(decimal Saving, IReadOnlyCollection<Piece> Pieces);

    private sealed class Calculation
    {
        private readonly PricingRequest _request;
        private readonly List<Offer> _offers;
        private readonly List<Piece> _pieces;
        private readonly decimal _subtotal;
        private readonly List<AppliedOffer> _applied = [];
        private int _pointsLeft;
        private int _pointsSpent;

        public Calculation(PricingRequest request, IEnumerable<Offer> offers)
        {
            _request = request;
            _offers = [.. offers.Where(IsMeantForThisCart).OrderBy(o => o.Id)];
            // Dearest first: groups are formed in the way that saves the customer the most.
            _pieces = [.. request.Items.SelectMany(i => Enumerable.Range(0, i.Quantity).Select(_ => new Piece(i.Product)))
                .OrderByDescending(p => p.Price).ThenBy(p => p.Product.Id)];
            _subtotal = _pieces.Sum(p => p.Price);
            _pointsLeft = request.Customer?.Points ?? 0;
        }

        public Quote Run()
        {
            ApplyProductOffers();
            var goods = _subtotal - _applied.Sum(o => o.Amount);

            goods -= ApplyBest(OfferType.Basket, OfferEffect.Price, goods, goods);
            ApplyBest(OfferType.Delivery, OfferEffect.Delivery, goods, _request.DeliveryCost);
            foreach (var offer in Offers(OfferType.Gift).Where(o => Reaches(o.Rule, goods) && HasRequired(o.Rule) && CanPay(o.Rule)))
                foreach (var product in offer.Rule.Rewarded.Products)
                    Apply(offer, OfferEffect.Gift, 0, product);
            if (_request.Customer is { } customer)
            {
                ApplyBest(OfferType.Cashback, OfferEffect.Cashback, goods, goods);
                if (customer is { WasReferred: true, OrderCount: 0 })
                    // Not a part of the price, so it may exceed it.
                    ApplyBest(OfferType.Referral, OfferEffect.Referral, goods, decimal.MaxValue);
            }

            return new Quote(_subtotal, _request.DeliveryCost, _applied, _pointsSpent);
        }

        private void ApplyProductOffers()
        {
            var waiting = _offers.Where(o => o.Rule.Type is < OfferType.Basket and not OfferType.Gift).ToList();
            while (true)
            {
                var best = waiting.Where(o => Reaches(o.Rule, _subtotal) && CanPay(o.Rule))
                    .Select(o => (Offer: o, Proposal: Propose(o)))
                    .Where(p => p.Proposal.Saving > 0).OrderByDescending(p => p.Proposal.Saving).FirstOrDefault();
                if (best.Offer is null) return;

                Apply(best.Offer, OfferEffect.Price, best.Proposal.Saving);
                foreach (var piece in best.Proposal.Pieces) piece.Taken = true;
                waiting.Remove(best.Offer);
            }
        }

        private Proposal Propose(Offer offer)
        {
            var rule = offer.Rule;
            var free = _pieces.Where(p => !p.Taken).ToList();
            var matching = free.Where(p => rule.Rewarded.IsEmpty() || rule.Rewarded.Contains(p.Product)).ToList();
            return rule.Type switch
            {
                OfferType.SpecialPrices => EachPiece(free,
                    p => p.Price - (offer.Lines.FirstOrDefault(l => l.ProductId == p.Product.Id)?.Price ?? p.Price)),
                OfferType.ItemDiscount when rule.ValueFor(matching.Count) is { } value =>
                    EachPiece(matching, p => rule.Off(p.Price, value)),
                OfferType.CrossSell when HasRequired(rule) =>
                    EachPiece(matching.Where(p => !rule.Required.Contains(p.Product)), p => rule.Off(p.Price, rule.Value)),
                OfferType.BuyXGetY => BuyXGetY(rule, matching),
                OfferType.MixAndMatch => Sets(rule, matching.Chunk(rule.BuyQuantity).Where(set => set.Length == rule.BuyQuantity)),
                OfferType.Bundle => Sets(rule, Bundles(rule, free)),
                _ => new Proposal(0, [])
            };
        }

        private static Proposal EachPiece(IEnumerable<Piece> pieces, Func<Piece, decimal> saving)
        {
            var cheaper = pieces.Select(p => (Piece: p, Saving: saving(p))).Where(p => p.Saving > 0).ToList();
            return new Proposal(cheaper.Sum(p => p.Saving), [.. cheaper.Select(p => p.Piece)]);
        }

        private static Proposal BuyXGetY(OfferRule rule, List<Piece> matching)
        {
            var size = rule.BuyQuantity + rule.GetQuantity;
            var groups = matching.Chunk(size).Where(g => g.Length == size).ToList();
            if (rule.OncePerOrder && groups.Count > 0)
                groups = [[.. matching.Take(rule.BuyQuantity), .. matching.TakeLast(rule.GetQuantity)]];

            // The pieces are sorted by price, so the last ones of a group are its cheapest.
            var saving = groups.SelectMany(g => g.TakeLast(rule.GetQuantity)).Sum(p => rule.Off(p.Price, rule.Value));
            return new Proposal(saving, [.. groups.SelectMany(g => g)]);
        }

        /// <summary>One discount on every set as a whole.</summary>
        private static Proposal Sets(OfferRule rule, IEnumerable<IReadOnlyCollection<Piece>> sets)
        {
            var cheaper = sets.Select(set => (Set: set, Saving: rule.Off(set.Sum(p => p.Price), rule.Value)))
                .Where(s => s.Saving > 0).ToList();
            if (rule.OncePerOrder) cheaper = [.. cheaper.Take(1)];
            return new Proposal(cheaper.Sum(s => s.Saving), [.. cheaper.SelectMany(s => s.Set)]);
        }

        /// <summary>As many complete sets as the pieces allow, each with one piece for every part.</summary>
        private static IEnumerable<List<Piece>> Bundles(OfferRule rule, List<Piece> free)
        {
            var parts = rule.Required.Parts().ToList();
            var left = free.ToList();
            while (true)
            {
                var set = new List<Piece>();
                foreach (var part in parts)
                {
                    if (left.Find(p => part.Contains(p.Product)) is not { } piece) yield break;
                    left.Remove(piece);
                    set.Add(piece);
                }

                yield return set;
            }
        }

        /// <summary>Applies the offer of this type that gives the most and returns how much that is.</summary>
        private decimal ApplyBest(OfferType type, OfferEffect effect, decimal goods, decimal amount)
        {
            var best = Offers(type)
                .Where(o => Reaches(o.Rule, goods) && HasRequired(o.Rule) && CanPay(o.Rule))
                .Where(o => o.Rule.Delivery is null || o.Rule.Delivery == _request.Delivery)
                .Select(o => (Offer: o, Value: o.Rule.ValueFor(goods) is { } value ? o.Rule.Off(amount, value) : 0))
                .Where(o => o.Value > 0).OrderByDescending(o => o.Value).FirstOrDefault();
            if (best.Offer is null) return 0;

            Apply(best.Offer, effect, best.Value);
            return best.Value;
        }

        private void Apply(Offer offer, OfferEffect effect, decimal amount, int? gift = null)
        {
            // Several gifts of one offer are paid for once.
            if (offer.Rule.Activation == OfferActivation.Points && _applied.TrueForAll(o => o.OfferId != offer.Id))
            {
                _pointsLeft -= offer.Rule.PointsCost;
                _pointsSpent += offer.Rule.PointsCost;
            }

            _applied.Add(new AppliedOffer(offer.Id, offer.Title, effect, amount, gift));
        }

        private IEnumerable<Offer> Offers(OfferType type) => _offers.Where(o => o.Rule.Type == type);

        private bool CanPay(OfferRule rule) => rule.Activation != OfferActivation.Points || rule.PointsCost <= _pointsLeft;

        private bool HasRequired(OfferRule rule) =>
            rule.Required.IsEmpty() || _pieces.Exists(p => rule.Required.Contains(p.Product));

        /// <summary>For product offers the quantity counts matching products, otherwise the whole cart.</summary>
        private bool Reaches(OfferRule rule, decimal amount) =>
            _pieces.Count > 0 && amount >= rule.MinSpend && rule.MinQuantity <= (rule.Type == OfferType.ItemDiscount
                ? _pieces.Count(p => !p.Taken && (rule.Rewarded.IsEmpty() || rule.Rewarded.Contains(p.Product)))
                : _pieces.Count);

        private bool IsMeantForThisCart(Offer offer) =>
            offer.IsActive(_request.Now) && IsActivated(offer) && IsMeantForCustomer(offer.Rule) && HasUsesLeft(offer);

        private bool IsActivated(Offer offer) => offer.Rule.Activation switch
        {
            OfferActivation.Automatic => true,
            OfferActivation.CouponCode => _request.Codes.Contains(offer.Code),
            OfferActivation.Voucher => _request.VoucherOfferIds.Contains(offer.Id),
            OfferActivation.AssignedCustomer => _request.Customer is { } c && offer.Rule.CustomerIds.Contains(c.Id),
            OfferActivation.Points => _request.RedeemedOfferIds.Contains(offer.Id),
            OfferActivation.PaymentMethod => _request.Payment == offer.Rule.Payment,
            _ => false
        };

        private bool IsMeantForCustomer(OfferRule rule) => rule.Audience switch
        {
            OfferAudience.Everyone => true,
            OfferAudience.FirstOrder => _request.Customer is { OrderCount: 0 },
            OfferAudience.ReturningCustomer => _request.Customer is { OrderCount: > 0 },
            OfferAudience.CustomerGroup => _request.Customer?.Groups.Contains(rule.Group!, StringComparer.OrdinalIgnoreCase) == true,
            OfferAudience.Birthday => _request.Customer?.Birthday is { } birthday && IsBirthdayWeek(birthday),
            OfferAudience.AbandonedCart => _request.CartPause >= TimeSpan.FromHours(rule.IdleHours),
            _ => false
        };

        private bool IsBirthdayWeek(DateOnly birthday)
        {
            var today = DateOnly.FromDateTime(_request.Now);
            // Last year's as well: a week that starts on 30 December ends in January.
            return new[] { today.Year, today.Year - 1 }.Where(year => year >= birthday.Year)
                .Select(year => today.DayNumber - birthday.AddYears(year - birthday.Year).DayNumber)
                .Any(days => days is >= 0 and < BirthdayDays);
        }

        private bool HasUsesLeft(Offer offer)
        {
            var uses = _request.Customer?.Uses.Where(u => u.OfferId == offer.Id).ToList() ?? [];
            if (offer.Rule.Audience == OfferAudience.Birthday && uses.Exists(u => u.UsedAt > _request.Now.AddMonths(-11))) return false;
            return offer.Rule.UsesPerCustomer is not { } limit || (_request.Customer is not null && uses.Count < limit);
        }
    }
}
