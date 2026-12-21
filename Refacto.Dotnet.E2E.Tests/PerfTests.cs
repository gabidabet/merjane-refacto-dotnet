using System.Diagnostics;
using System.Net;

namespace Refacto.Dotnet.E2E.Tests
{
    /// <summary>
    /// Coarse performance guards, not benchmarks: they catch an order-of-magnitude regression.
    /// Override the budget on a slower machine with E2E_P95_BUDGET_MS. Run alone with: dotnet test --filter Category=Perf
    /// </summary>
    [Trait("Category", "Perf")]
    [Collection("Perf")]
    public class PerfTests : IClassFixture<E2EApi>
    {
        private static readonly double P95BudgetMs =
            double.TryParse(Environment.GetEnvironmentVariable("E2E_P95_BUDGET_MS"), out double budget) ? budget : 250;

        private readonly HttpClient _client;

        public PerfTests(E2EApi api)
        {
            _client = api.Client;
        }

        [Fact]
        public async Task ProcessOrder_200SequentialCalls_StaysUnderTheP95Budget()
        {
            _ = await TimedCall(); // warm-up: JIT, routing, DI

            double[] timings = new double[200];
            for (int i = 0; i < timings.Length; i++)
            {
                timings[i] = await TimedCall();
            }

            AssertP95(timings);
        }

        [Fact]
        public async Task ProcessOrder_20ConcurrentClientsWith10CallsEach_AllSucceedUnderTheP95Budget()
        {
            _ = await TimedCall(); // warm-up

            double[][] perClient = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
            {
                double[] timings = new double[10];
                for (int i = 0; i < timings.Length; i++)
                {
                    timings[i] = await TimedCall();
                }
                return timings;
            }));

            AssertP95(perClient.SelectMany(clientTimings => clientTimings).ToArray());
        }

        private async Task<double> TimedCall()
        {
            long start = Stopwatch.GetTimestamp();
            HttpResponseMessage response = await _client.PostAsync($"/orders/{E2EApi.KnownOrderId}/processOrder", null);
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return elapsed;
        }

        private static void AssertP95(double[] timings)
        {
            double[] sorted = timings.OrderBy(timing => timing).ToArray();
            double p95 = sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
            Assert.True(p95 <= P95BudgetMs, $"p95 was {p95:F1} ms over {sorted.Length} calls (budget {P95BudgetMs} ms, max {sorted[^1]:F1} ms)");
        }
    }

    [CollectionDefinition("Perf", DisableParallelization = true)]
    public class PerfCollection
    {
    }
}
