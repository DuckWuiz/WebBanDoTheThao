using System;
using System.Collections.Generic;
using System.Linq;

namespace WebBanDoTheThao.Models
{
    public class AprioriRecommendationResult
    {
        public int ProductId { get; set; }
        public int SupportCount { get; set; }
        public double Support { get; set; }
        public double Confidence { get; set; }
        public double Lift { get; set; }
        public double Score { get; set; }

        public string Reason
        {
            get
            {
                return string.Format(
                    "Mua cùng {0:P0} | support {1:P0} | lift {2:0.##}",
                    Confidence,
                    Support,
                    Lift);
            }
        }
    }

    public class AprioriRecommendationService
    {
        private readonly double minSupportRatio;
        private readonly double minConfidence;

        public AprioriRecommendationService(double minSupportRatio, double minConfidence)
        {
            this.minSupportRatio = minSupportRatio;
            this.minConfidence = minConfidence;
        }

        public List<AprioriRecommendationResult> Recommend(
            int currentProductId,
            IEnumerable<IEnumerable<int>> transactionSource,
            int take)
        {
            var transactions = NormalizeTransactions(transactionSource);
            if (!transactions.Any() || take <= 0)
            {
                return new List<AprioriRecommendationResult>();
            }

            var totalTransactions = transactions.Count;
            var minSupportCount = Math.Max(1, (int)Math.Ceiling(totalTransactions * minSupportRatio));

            // L1: các sản phẩm phổ biến đơn lẻ, đúng với bước L1 trong mã giả Apriori.
            var frequentSingleItems = transactions
                .SelectMany(t => t)
                .GroupBy(id => id)
                .Select(g => new
                {
                    ProductId = g.Key,
                    Count = g.Count()
                })
                .Where(x => x.Count >= minSupportCount)
                .ToDictionary(x => x.ProductId, x => x.Count);

            if (!frequentSingleItems.ContainsKey(currentProductId))
            {
                return new List<AprioriRecommendationResult>();
            }

            var basketsWithCurrentProduct = transactions
                .Where(t => t.Contains(currentProductId))
                .ToList();

            if (!basketsWithCurrentProduct.Any())
            {
                return new List<AprioriRecommendationResult>();
            }

            // C2: tạo ứng viên cặp {sản phẩm hiện tại, sản phẩm khác} từ L1.
            var candidatePairCounts = basketsWithCurrentProduct
                .SelectMany(t => t.Where(id => id != currentProductId && frequentSingleItems.ContainsKey(id)))
                .GroupBy(id => id)
                .Select(g => new
                {
                    ProductId = g.Key,
                    PairCount = g.Count()
                })
                .Where(x => x.PairCount >= minSupportCount)
                .ToList();

            // L2 + luật kết hợp: currentProductId -> ProductId.
            return candidatePairCounts
                .Select(x =>
                {
                    var support = (double)x.PairCount / totalTransactions;
                    var confidence = (double)x.PairCount / frequentSingleItems[currentProductId];
                    var targetSupport = (double)frequentSingleItems[x.ProductId] / totalTransactions;
                    var lift = targetSupport > 0 ? confidence / targetSupport : 0;

                    return new AprioriRecommendationResult
                    {
                        ProductId = x.ProductId,
                        SupportCount = x.PairCount,
                        Support = support,
                        Confidence = confidence,
                        Lift = lift,
                        Score = confidence * 100 + lift * 10 + support * 5
                    };
                })
                .Where(x => x.Confidence >= minConfidence)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.SupportCount)
                .Take(take)
                .ToList();
        }

        private List<HashSet<int>> NormalizeTransactions(IEnumerable<IEnumerable<int>> transactionSource)
        {
            return (transactionSource ?? Enumerable.Empty<IEnumerable<int>>())
                .Select(t => new HashSet<int>((t ?? Enumerable.Empty<int>()).Where(id => id > 0)))
                .Where(t => t.Count > 1)
                .ToList();
        }
    }
}
