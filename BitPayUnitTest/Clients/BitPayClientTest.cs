// Copyright (c) 2019 BitPay.
// All rights reserved.

using System.Net.Http;
using System.Text;

using BitPay;
using BitPay.Clients;

using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities.Encoders;

namespace BitPayUnitTest.Clients
{
    public class BitPayClientTest
    {
        private const string BaseUrl = "https://test.bitpay.com/";

        private readonly EcKey _ecKey = KeyUtils.CreateEcKey();
        private readonly RecordingHandler _handler = new();
        private readonly HttpClient _httpClient;
        private readonly BitPayClient _client;

        public BitPayClientTest()
        {
            _httpClient = new HttpClient(_handler);
            _client = new BitPayClient(_httpClient, BaseUrl, _ecKey);
        }

        [Fact]
        public async Task it_should_send_the_signed_json_when_it_has_non_ascii_characters()
        {
            const string json = "{\"buyer\":{\"name\":\"Jos\u00e9 \u015eahin\"}}";

            await _client.Post("invoices", json, true);
            AssertBodyAndSignature(json);

            await _client.Put("invoices/1", json);
            AssertBodyAndSignature(json);
        }

        [Fact]
        public async Task it_should_encode_query_parameters_and_sign_the_sent_url()
        {
            var parameters = new Dictionary<string, dynamic?> { { "token", "abc" }, { "orderId", "A 1&B" } };
            const string expectedUrl = BaseUrl + "invoices?token=abc&orderId=A%201%26B";

            await _client.Get("invoices", parameters);
            Assert.Equal(expectedUrl, _handler.Url);
            Assert.True(HasValidSignature());

            await _client.Delete("invoices", parameters);
            Assert.Equal(expectedUrl, _handler.Url);
            Assert.True(HasValidSignature());
        }

        [Fact]
        public async Task it_should_not_store_headers_on_the_shared_http_client()
        {
            await _client.Get("invoices", new Dictionary<string, dynamic?> { { "token", "abc" } });
            Assert.NotEqual("", _handler.Signature);
            Assert.Empty(_httpClient.DefaultRequestHeaders);

            await _client.Get("rates", signatureRequired: false);
            Assert.Equal("", _handler.Signature);
        }

        private void AssertBodyAndSignature(string json)
        {
            Assert.Equal(json, _handler.Body);
            Assert.True(HasValidSignature());
        }

        private bool HasValidSignature()
        {
            var curve = SecNamedCurves.GetByName("secp256k1");
            var domain = new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H);
            var publicKey = new ECPublicKeyParameters(curve.Curve.DecodePoint(Hex.Decode(_handler.Identity)), domain);
            var message = Encoding.UTF8.GetBytes(_handler.Url + _handler.Body);

            var verifier = SignerUtilities.GetSigner("SHA-256withECDSA");
            verifier.Init(false, publicKey);
            verifier.BlockUpdate(message, 0, message.Length);
            return verifier.VerifySignature(Hex.Decode(_handler.Signature));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public string Url { get; private set; } = "";
            public string Body { get; private set; } = "";
            public string Signature { get; private set; } = "";
            public string Identity { get; private set; } = "";

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Url = request.RequestUri!.AbsoluteUri;
                Body = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
                Signature = GetHeader(request, "x-signature");
                Identity = GetHeader(request, "x-identity");
                return new HttpResponseMessage { Content = new StringContent("{}") };
            }

            private static string GetHeader(HttpRequestMessage request, string name)
            {
                return request.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "";
            }
        }
    }
}
