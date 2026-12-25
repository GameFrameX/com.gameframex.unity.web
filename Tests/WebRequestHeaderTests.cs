#if !UNITY_WEBGL
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GameFrameX.Runtime;
using GameFrameX.Web.Runtime;
using NUnit.Framework;

namespace GameFrameX.Web.Tests
{
    /// <summary>
    /// 在本机接收原生请求，验证实际发出的请求头和正文。
    /// </summary>
    internal class WebRequestHeaderTests
    {
        /// <summary>
        /// 连续请求应各自携带与当前 JSON 正文对应的鉴权头。
        /// </summary>
        [Test]
        public async Task PostToString_SendsCurrentHeadersWithJsonBody()
        {
            var helperField = typeof(Utility.Json).GetField("s_JsonHelper", BindingFlags.Static | BindingFlags.NonPublic);
            var previousHelper = (Utility.Json.IJsonHelper)helperField.GetValue(null);
            try
            {
                Utility.Json.SetJsonHelper(new LitJsonHelper());
                var manager = new WebManager();
                using (var listener = new HttpListener())
                {
                    string address = $"http://127.0.0.1:{GetAvailablePort()}/";
                    listener.Prefixes.Add(address);
                    listener.Start();
                    for (int index = 0; index < 2; index++)
                    {
                        var form = new Dictionary<string, object> { ["message"] = $"Product 商品 \"{index}\"\n\\" };
                        var headers = new Dictionary<string, string>
                        {
                            ["Authorization"] = $"Bearer fixture-{index}",
                            ["Signature"] = $"signature-{index}",
                            ["X-Proto-Ver"] = $"version-{index}"
                        };
                        byte[] expectedBody = Encoding.UTF8.GetBytes(Utility.Json.ToJson(form));
                        var incoming = listener.GetContextAsync();
                        var result = manager.PostToString(address, form, null, headers);
                        manager.Update(0, 0);
                        Assert.That(await Task.WhenAny(incoming, result, Task.Delay(5000)), Is.SameAs(incoming));
                        var context = await incoming;
                        using (var body = new MemoryStream())
                        {
                            await context.Request.InputStream.CopyToAsync(body);
                            context.Response.Close(Encoding.UTF8.GetBytes("OK 收到"), true);
                            Assert.That((await result).Result, Is.EqualTo("OK 收到"));
                            Assert.That(body.ToArray(), Is.EqualTo(expectedBody));
                            foreach (var header in headers)
                            {
                                Assert.That(context.Request.Headers[header.Key], Is.EqualTo(header.Value), header.Key);
                            }
                        }
                    }
                }
            }
            finally
            {
                Utility.Json.SetJsonHelper(previousHelper);
            }
        }

        /// <summary>
        /// 由系统分配回环端口，避免占用固定的开发服务端口。
        /// </summary>
        private static int GetAvailablePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
        }
    }
}
#endif
