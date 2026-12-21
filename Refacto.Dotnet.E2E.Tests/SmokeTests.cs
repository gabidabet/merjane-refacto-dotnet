using System.Net;

namespace Refacto.Dotnet.E2E.Tests
{
    /// <summary>Fast checks that the application boots and answers. Run alone with: dotnet test --filter Category=Smoke</summary>
    [Trait("Category", "Smoke")]
    public class SmokeTests : IClassFixture<E2EApi>
    {
        private readonly HttpClient _client;

        public SmokeTests(E2EApi api)
        {
            _client = api.Client;
        }

        [Fact]
        public async Task ProcessOrder_ForAKnownOrder_Returns200WithItsId()
        {
            HttpResponseMessage response = await _client.PostAsync($"/orders/{E2EApi.KnownOrderId}/processOrder", null);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains($"\"id\":{E2EApi.KnownOrderId}", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task ProcessOrder_ForAnUnknownOrder_Returns500()
        {
            // Pinned current behaviour: an unknown order surfaces as a handled 500, never as a crash.
            HttpResponseMessage response = await _client.PostAsync("/orders/999/processOrder", null);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        [Fact]
        public async Task UnknownRoute_Returns404()
        {
            HttpResponseMessage response = await _client.GetAsync("/does-not-exist");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
