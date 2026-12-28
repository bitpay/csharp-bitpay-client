// Copyright (c) 2019 BitPay.
// All rights reserved.

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

using BitPay.Exceptions;
using BitPay.Logger;

namespace BitPay.Clients
{
    public class BitPayClient : IBitPayClient
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly EcKey? _ecKey;
        private readonly string? _platformInfo;

        public BitPayClient(HttpClient httpClient, string baseUrl, EcKey? ecKey, string? platformInfo = null)
        {
            this._httpClient = httpClient;
            this._baseUrl = baseUrl;
            this._ecKey = ecKey;
            this._platformInfo = platformInfo;
        }

        /// <summary>
        ///     Make a GET request
        /// </summary>
        /// <param name="uri">The URI to query</param>
        /// <param name="parameters">The request parameters</param>
        /// <param name="signatureRequired">Required signature</param>
        /// <returns>The HttpResponseMessage of the request</returns>
        /// <throws>BitPayApiException BitPayApiException class</throws>
        /// <throws>BitPayGenericException BitPayGenericException class</throws>
        public async Task<HttpResponseMessage> Get(string uri, Dictionary<string, dynamic?>? parameters = null,
            bool signatureRequired = true)
        {
            var requestUri = GetRequestUri(uri, parameters);
            using var request = CreateRequest(HttpMethod.Get, requestUri, null, signatureRequired);

            LoggerProvider.GetLogger().LogRequest("GET", requestUri.AbsoluteUri, null);

            HttpResponseMessage result = null!;

            try
            {
                result = await _httpClient.SendAsync(request).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                BitPayExceptionProvider.ThrowApiExceptionWithMessage(e.Message);
            }

            return result;
        }

        /// <summary>
        ///     Make a DELETE request
        /// </summary>
        /// <param name="uri">The URI to request</param>
        /// <param name="parameters">The parameters of the request</param>
        /// <returns>The HttpResponseMessage of the request</returns>
        public async Task<HttpResponseMessage> Delete(string uri, Dictionary<string, dynamic?>? parameters = null)
        {
            var requestUri = GetRequestUri(uri, parameters);
            using var request = CreateRequest(HttpMethod.Delete, requestUri, null, parameters != null);

            LoggerProvider.GetLogger().LogRequest("DELETE", requestUri.AbsoluteUri, null);
            
            HttpResponseMessage result = null!;
            
            try
            {
                result = await _httpClient.SendAsync(request).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                BitPayExceptionProvider.ThrowApiExceptionWithMessage(e.Message);
            }

            return result;
        }

        public async Task<HttpResponseMessage> Post(string uri, string json, bool signatureRequired = false)
        {
            var requestUri = GetRequestUri(uri);
            using var request = CreateRequest(HttpMethod.Post, requestUri, json, signatureRequired);

            HttpResponseMessage result = null!;
            
            LoggerProvider.GetLogger().LogRequest("POST", requestUri.ToString(), request.Content?.ToString());
            
            try
            {
                result = await _httpClient.SendAsync(request).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                BitPayExceptionProvider.ThrowApiExceptionWithMessage(e.Message);
            }

            return result;
        }

        public async Task<HttpResponseMessage> Put(string uri, string json)
        {
            var requestUri = GetRequestUri(uri);
            using var request = CreateRequest(HttpMethod.Put, requestUri, json, true);

            HttpResponseMessage result = null!;
            
            LoggerProvider.GetLogger().LogRequest("PUT", requestUri.ToString(), request.Content?.ToString());
            
            try
            {
                result = await _httpClient.SendAsync(request).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                BitPayExceptionProvider.ThrowApiExceptionWithMessage(e.Message);
            }

            return result;
        }

        private Uri GetRequestUri(string uri, Dictionary<string, dynamic?>? parameters = null)
        {
            var fullUrl = _baseUrl + uri;

            if (parameters != null)
            {
                var query = new List<string>();
                foreach (var entry in parameters)
                {
                    string value = entry.Value?.ToString() ?? "";
                    query.Add(entry.Key + "=" + Uri.EscapeDataString(value));
                }

                fullUrl += "?" + string.Join("&", query);
            }

            return new Uri(fullUrl);
        }

        // The headers belong to the request and not to the shared HttpClient, because
        // one client can send several requests at the same time.
        private HttpRequestMessage CreateRequest(HttpMethod method, Uri requestUri, string? json, bool signatureRequired)
        {
            var request = new HttpRequestMessage(method, requestUri);

            request.Headers.Add("x-accept-version", Config.BitPayApiVersion);
            request.Headers.Add("x-bitpay-plugin-info", Config.BitPayPluginInfo);
            request.Headers.Add("x-bitpay-api-frame", Config.BitPayApiFrame);
            request.Headers.Add("x-bitpay-api-frame-version", Config.BitPayApiFrameVersion);

            if (!string.IsNullOrEmpty(this._platformInfo)) {
                request.Headers.Add("x-bitPay-platform-info", this._platformInfo);
            }

            if (json != null)
            {
                request.Content = new StringContent(json, Encoding.UTF8);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            if (signatureRequired)
            {
                request.Headers.Add("x-signature", KeyUtils.Sign(_ecKey, requestUri.AbsoluteUri + json));
                request.Headers.Add("x-identity", KeyUtils.BytesToHex(_ecKey?.GetPublicKey()));
            }

            return request;
        }
    }
}
