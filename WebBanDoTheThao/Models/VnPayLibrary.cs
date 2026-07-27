using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace WebBanDoTheThao.Models
{
    public class VnPayLibrary
    {
        private readonly SortedList<string, string> _requestData = new SortedList<string, string>(new VnPayCompare());
        private readonly SortedList<string, string> _responseData = new SortedList<string, string>(new VnPayCompare());

        public void AddRequestData(string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                _requestData.Add(key, value);
            }
        }

        public void AddResponseData(string key, string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                _responseData.Add(key, value);
            }
        }

        public string GetResponseData(string key)
        {
            string value;
            if (_responseData.TryGetValue(key, out value))
            {
                return value;
            }
            return string.Empty;
        }

        public string CreateRequestUrl(string baseUrl, string vnpHashSecret)
        {
            StringBuilder data = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in _requestData)
            {
                if (!string.IsNullOrEmpty(kv.Value))
                {
                    data.Append(WebUtility.UrlEncode(kv.Key) + "=" + WebUtility.UrlEncode(kv.Value) + "&");
                }
            }
            string queryString = data.ToString();
            if (queryString.Length > 0)
            {
                queryString = queryString.Remove(queryString.Length - 1);
            }
            
            // Raw data to hash
            StringBuilder rawData = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in _requestData)
            {
                if (!string.IsNullOrEmpty(kv.Value))
                {
                    rawData.Append(kv.Key + "=" + WebUtility.UrlEncode(kv.Value) + "&");
                }
            }
            string rawDataStr = rawData.ToString();
            if (rawDataStr.Length > 0)
            {
                rawDataStr = rawDataStr.Remove(rawDataStr.Length - 1);
            }

            string vnpSecureHash = HmacSha512(vnpHashSecret, rawDataStr);
            string paymentUrl = baseUrl + "?" + queryString + "&vnp_SecureHash=" + vnpSecureHash;
            
            try
            {
                string logContent = string.Format("--- REQUEST ---{0}Time: {1}{0}RawDataStr: {2}{0}HashSecret: {3}{0}SecureHash: {4}{0}PaymentUrl: {5}{0}{0}",
                    Environment.NewLine, DateTime.Now, rawDataStr, vnpHashSecret, vnpSecureHash, paymentUrl);
                System.IO.File.AppendAllText("D:\\WebBanDoTheThao\\vnpay_log.txt", logContent);
            }
            catch {}

            return paymentUrl;
        }

        public bool ValidateSignature(string inputHash, string secretKey)
        {
            StringBuilder rawData = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in _responseData)
            {
                if (!kv.Key.StartsWith("vnp_SecureHash"))
                {
                    rawData.Append(kv.Key + "=" + WebUtility.UrlEncode(kv.Value) + "&");
                }
            }
            string rawDataStr = rawData.ToString();
            if (rawDataStr.Length > 0)
            {
                rawDataStr = rawDataStr.Remove(rawDataStr.Length - 1);
            }

            string myChecksum = HmacSha512(secretKey, rawDataStr);
            return myChecksum.Equals(inputHash, StringComparison.InvariantCultureIgnoreCase);
        }

        private string HmacSha512(string key, string inputData)
        {
            var hash = new StringBuilder();
            byte[] keyBytes = Encoding.UTF8.GetBytes(key);
            byte[] inputBytes = Encoding.UTF8.GetBytes(inputData);
            using (var hmac = new HMACSHA512(keyBytes))
            {
                byte[] hashValue = hmac.ComputeHash(inputBytes);
                foreach (var theByte in hashValue)
                {
                    hash.Append(theByte.ToString("x2"));
                }
            }
            return hash.ToString();
        }
    }

    public class VnPayCompare : IComparer<string>
    {
        public int Compare(string x, string y)
        {
            if (x == y) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            var vnpCompare = CompareInfo.GetCompareInfo("en-US");
            return vnpCompare.Compare(x, y, CompareOptions.Ordinal);
        }
    }
}
