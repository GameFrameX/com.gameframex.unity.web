using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using GameFrameX.Runtime;
#if UNITY_WEBGL
using UnityEngine.Networking;
#endif

namespace GameFrameX.Web.Runtime
{
    /// <summary>
    /// Web请求管理器,实现HTTP GET和POST请求功能
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public partial class WebManager : IGameFrameworkModule, IWebManager, IUpdatableModule, IShutdownableModule
    {
        // 用于构建URL的StringBuilder
        private readonly StringBuilder m_StringBuilder = new StringBuilder(256);

        // 等待处理的普通请求队列
        private readonly Queue<WebJsonData> m_WaitingNormalQueue = new Queue<WebJsonData>(256);

        // 正在处理的普通请求列表
        private readonly List<WebJsonData> m_SendingNormalList = new List<WebJsonData>(16);

        // JSON内容类型常量
        private const string JsonContentType = "application/json; charset=utf-8";

        // 超时时间(秒)
        private float m_Timeout = 5f;

        private readonly Dictionary<string, object> m_BaseForm = new Dictionary<string, object>(64);
        private readonly Dictionary<string, string> m_BaseHeader = new Dictionary<string, string>(64);
        private readonly Dictionary<string, string> m_BaseQueryString = new Dictionary<string, string>(64);

        /// <summary>
        /// 构造函数
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public WebManager()
        {
            MaxConnectionPerServer = 8;
            Timeout = 5f;
            if (GameFrameXOptions.TryGet<WebOptions>(out var webOptions))
            {
                Timeout = webOptions.Timeout;
            }
        }

        /// <summary>
        /// 获取或设置超时时间(秒)
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public float Timeout
        {
            get { return m_Timeout; }
            set
            {
                m_Timeout = value;
                RequestTimeout = TimeSpan.FromSeconds(value);
            }
        }

        /// <summary>
        /// 获取或设置每个服务器的最大连接数
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public int MaxConnectionPerServer { get; set; }

        /// <summary>
        /// 获取或设置请求超时时间
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public TimeSpan RequestTimeout { get; set; }

        /// <summary>
        /// 更新处理请求队列
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            lock (m_StringBuilder)
            {
                if (m_SendingNormalList.Count < MaxConnectionPerServer)
                {
                    if (m_WaitingNormalQueue.Count > 0)
                    {
                        var webJsonData = m_WaitingNormalQueue.Dequeue();

                        if (webJsonData.UniTaskCompletionStringSource != null)
                        {
                            MakeJsonStringRequest(webJsonData);
                        }
                        else
                        {
                            MakeJsonBytesRequest(webJsonData);
                        }

                        m_SendingNormalList.Add(webJsonData);
                    }
                }

                UpdateBinary(elapseSeconds, realElapseSeconds);
            }
        }

        /// <summary>
        /// 关闭时清理资源
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public void Shutdown()
        {
            while (m_WaitingNormalQueue.Count > 0)
            {
                var webData = m_WaitingNormalQueue.Dequeue();
                ReferencePool.Release(webData);
            }

            m_WaitingNormalQueue.Clear();
            while (m_SendingNormalList.Count > 0)
            {
                var webData = m_SendingNormalList[0];
                m_SendingNormalList.RemoveAt(0);
                ReferencePool.Release(webData);
            }

            m_SendingNormalList.Clear();
            ShutdownBinary();
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> GetToString(string url, object userData = null)
        {
            return GetToString(url, null, null, userData);
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> GetToBytes(string url, object userData = null)
        {
            return GetToBytes(url, null, null, userData);
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="queryString">请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> GetToString(string url, Dictionary<string, string> queryString, object userData = null)
        {
            return GetToString(url, queryString, null, userData);
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="queryString">请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> GetToBytes(string url, Dictionary<string, string> queryString, object userData = null)
        {
            return GetToBytes(url, queryString, null, userData);
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="queryString">请求参数</param>
        /// <param name="header">请求头</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> GetToString(string url, Dictionary<string, string> queryString, Dictionary<string, string> header, object userData = null)
        {
            var uniTaskCompletionSource = new TaskCompletionSource<WebStringResult>();
            queryString = MergeQueryString(queryString);
            header = MergeHeader(header);
            url = UrlHandler(url, queryString);

            WebJsonData webJsonData = WebJsonData.Create(url, header, true, uniTaskCompletionSource, userData);
            m_WaitingNormalQueue.Enqueue(webJsonData);
            return uniTaskCompletionSource.Task;
        }

        /// <summary>
        /// 处理JSON字符串请求
        /// </summary>
        private async void MakeJsonStringRequest(WebJsonData webJsonData)
        {
#if ENABLE_GAMEFRAMEX_WEB_SEND_LOG
            Log.Debug($"Web Request: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)}");
#endif

#if UNITY_WEBGL
            UnityWebRequest unityWebRequest;
            if (webJsonData.IsGet)
            {
                unityWebRequest = UnityWebRequest.Get(webJsonData.URL);
            }
            else
            {
                unityWebRequest = UnityWebRequest.Post(webJsonData.URL, string.Empty);
            }

            unityWebRequest.certificateHandler = new DefaultBypassCertificate();
            unityWebRequest.timeout = (int)RequestTimeout.TotalSeconds;
            if (webJsonData.Form != null && webJsonData.Form.Count > 0)
            {
                unityWebRequest.SetRequestHeader("Content-Type", "application/json");
                string body = GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form);
                byte[] postData = Encoding.UTF8.GetBytes(body);
                unityWebRequest.uploadHandler = new UploadHandlerRaw(postData);
            }

            if (webJsonData.Header != null && webJsonData.Header.Count > 0)
            {
                foreach (var kv in webJsonData.Header)
                {
                    unityWebRequest.SetRequestHeader(kv.Key, kv.Value);
                }
            }

            var asyncOperation = unityWebRequest.SendWebRequest();
            asyncOperation.completed += (asyncOperation2) =>
            {
                m_SendingNormalList.Remove(webJsonData);
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {unityWebRequest.error} {unityWebRequest.downloadHandler.text}");
#endif
                // 服务器给出了 HTTP 应答（含 4xx/5xx）就把状态码和正文交给调用方按业务判断，只有网络层失败才抛异常。
                if (!unityWebRequest.isHttpError && (unityWebRequest.isNetworkError || unityWebRequest.error != null))
                {
                    webJsonData.UniTaskCompletionStringSource.TrySetException(new Exception(unityWebRequest.error));
                    ReferencePool.Release(webJsonData);
                    return;
                }

                webJsonData.UniTaskCompletionStringSource.SetResult(new WebStringResult(webJsonData.UserData, unityWebRequest.downloadHandler.text, unityWebRequest.responseCode));
                ReferencePool.Release(webJsonData);
            };
#else
            try
            {
                HttpWebRequest request = WebRequest.CreateHttp(webJsonData.URL);
                request.Method = webJsonData.IsGet ? WebRequestMethods.Http.Get : WebRequestMethods.Http.Post;
                request.Timeout = (int)RequestTimeout.TotalMilliseconds; // 设置请求超时时间
                request.Credentials = CredentialCache.DefaultCredentials;
                if (webJsonData.Header != null && webJsonData.Header.Count > 0)
                {
                    foreach (var kv in webJsonData.Header)
                    {
                        request.Headers[kv.Key] = kv.Value;
                    }
                }

                if (webJsonData.Form != null && webJsonData.Form.Count > 0)
                {
                    request.ContentType = "application/json";
                    string body = GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form);
                    byte[] postData = Encoding.UTF8.GetBytes(body);
                    request.ContentLength = postData.Length;
                    using (Stream requestStream = request.GetRequestStream())
                    {
                        await requestStream.WriteAsync(postData, 0, postData.Length);
                    }
                }

                using (HttpWebResponse response = (HttpWebResponse)await request.GetResponseAsync())
                {
                    using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                    {
                        string content = await reader.ReadToEndAsync();
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                        Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {content}");
#endif
                        webJsonData.UniTaskCompletionStringSource.SetResult(new WebStringResult(webJsonData.UserData, content, (long)response.StatusCode));
                    }
                }
            }
            catch (WebException e)
            {
                // 协议错误（HTTP 4xx/5xx）：服务器已经给出应答，把状态码和正文作为结果返回，不作为传输异常抛出。
                if (e.Response is HttpWebResponse errorResponse)
                {
                    await SetHttpErrorResultAsync(webJsonData, errorResponse);
                    return;
                }

                // 捕获超时异常
                if (e.Status == WebExceptionStatus.Timeout)
                {
                    webJsonData.UniTaskCompletionStringSource.SetException(new TimeoutException(e.Message));
                    return;
                }
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                webJsonData.UniTaskCompletionStringSource.SetException(e);
            }
            catch (IOException e)
            {
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                webJsonData.UniTaskCompletionStringSource.SetException(e);
            }
            catch (Exception e)
            {
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                webJsonData.UniTaskCompletionStringSource.SetException(e);
            }
            finally
            {
                m_SendingNormalList.Remove(webJsonData);
                ReferencePool.Release(webJsonData);
            }
#endif
        }

        /// <summary>
        /// 处理JSON字节数组请求
        /// </summary>
        private async void MakeJsonBytesRequest(WebJsonData webJsonData)
        {
#if ENABLE_GAMEFRAMEX_WEB_SEND_LOG
            Log.Debug($"Web Request: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)}");
#endif

#if UNITY_WEBGL
            UnityWebRequest unityWebRequest;
            if (webJsonData.IsGet)
            {
                unityWebRequest = UnityWebRequest.Get(webJsonData.URL);
            }
            else
            {
                unityWebRequest = UnityWebRequest.Post(webJsonData.URL, string.Empty);
            }

            unityWebRequest.certificateHandler = new DefaultBypassCertificate();
            unityWebRequest.timeout = (int)RequestTimeout.TotalSeconds;
            if (webJsonData.Form != null && webJsonData.Form.Count > 0)
            {
                unityWebRequest.SetRequestHeader("Content-Type", "application/json");
                string body = GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form);
                byte[] postData = Encoding.UTF8.GetBytes(body);
                unityWebRequest.uploadHandler = new UploadHandlerRaw(postData);
            }

            if (webJsonData.Header != null && webJsonData.Header.Count > 0)
            {
                foreach (var kv in webJsonData.Header)
                {
                    unityWebRequest.SetRequestHeader(kv.Key, kv.Value);
                }
            }

            var asyncOperation = unityWebRequest.SendWebRequest();
            asyncOperation.completed += (asyncOperation2) =>
            {
                m_SendingNormalList.Remove(webJsonData);
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {unityWebRequest.error} {unityWebRequest.downloadHandler.data}");
#endif
                // 服务器给出了 HTTP 应答（含 4xx/5xx）就把状态码和正文交给调用方按业务判断，只有网络层失败才抛异常。
                if (!unityWebRequest.isHttpError && (unityWebRequest.isNetworkError || unityWebRequest.error != null))
                {
                    webJsonData.UniTaskCompletionBytesSource.TrySetException(new Exception(unityWebRequest.error));
                    ReferencePool.Release(webJsonData);
                    return;
                }

                webJsonData.UniTaskCompletionBytesSource.SetResult(new WebBufferResult(webJsonData.UserData, unityWebRequest.downloadHandler.data, unityWebRequest.responseCode));
                ReferencePool.Release(webJsonData);
            };
#else
            try
            {
                HttpWebRequest request = WebRequest.CreateHttp(webJsonData.URL);
                request.Method = webJsonData.IsGet ? WebRequestMethods.Http.Get : WebRequestMethods.Http.Post;
                request.Timeout = (int)RequestTimeout.TotalMilliseconds; // 设置请求超时时间
                request.Credentials = CredentialCache.DefaultCredentials;
                if (webJsonData.Header != null && webJsonData.Header.Count > 0)
                {
                    foreach (var kv in webJsonData.Header)
                    {
                        request.Headers[kv.Key] = kv.Value;
                    }
                }

                if (webJsonData.Form != null && webJsonData.Form.Count > 0)
                {
                    request.ContentType = "application/json";
                    string body = GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form);
                    byte[] postData = Encoding.UTF8.GetBytes(body);
                    request.ContentLength = postData.Length;
                    using (Stream requestStream = request.GetRequestStream())
                    {
                        await requestStream.WriteAsync(postData, 0, postData.Length);
                    }
                }

                using (HttpWebResponse response = (HttpWebResponse)await request.GetResponseAsync())
                {
                    using (Stream responseStream = response.GetResponseStream())
                    {
                        using (var ms = new MemoryStream())
                        {
                            await responseStream.CopyToAsync(ms);
                            var resultData = ms.ToArray();
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                        Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {resultData}");
#endif
                        webJsonData.UniTaskCompletionBytesSource.SetResult(new WebBufferResult(webJsonData.UserData, resultData, (long)response.StatusCode)); // 将流的内容复制到内存流中并转换为byte数组
                        }
                    }
                }
            }
            catch (WebException e)
            {
                // 协议错误（HTTP 4xx/5xx）：服务器已经给出应答，把状态码和正文作为结果返回，不作为传输异常抛出。
                if (e.Response is HttpWebResponse errorResponse)
                {
                    await SetHttpErrorResultAsync(webJsonData, errorResponse);
                    return;
                }

#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                // 捕获超时异常
                if (e.Status == WebExceptionStatus.Timeout)
                {
                    webJsonData.UniTaskCompletionBytesSource.SetException(new TimeoutException(e.Message));
                    return;
                }

                webJsonData.UniTaskCompletionBytesSource.SetException(e);
            }
            catch (IOException e)
            {
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                webJsonData.UniTaskCompletionBytesSource.SetException(e);
            }
            catch (Exception e)
            {
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#endif
                webJsonData.UniTaskCompletionBytesSource.SetException(e);
            }
            finally
            {
                m_SendingNormalList.Remove(webJsonData);
                ReferencePool.Release(webJsonData);
            }
#endif
        }

        /// <summary>
        /// 把 HTTP 错误应答（4xx/5xx）的状态码和正文作为结果返回。正文读取失败时按空正文处理，状态码仍然有效。
        /// </summary>
        private static async Task SetHttpErrorResultAsync(WebJsonData webJsonData, HttpWebResponse response)
        {
            using (response)
            {
                var status = (long)response.StatusCode;
                byte[] bytes = null;
                string text = null;
                try
                {
                    using (var stream = response.GetResponseStream())
                    {
                        if (stream != null)
                        {
                            if (webJsonData.UniTaskCompletionBytesSource != null)
                            {
                                using (var buffer = new MemoryStream())
                                {
                                    await stream.CopyToAsync(buffer);
                                    bytes = buffer.ToArray();
                                }
                            }
                            else
                            {
                                using (var reader = new StreamReader(stream))
                                {
                                    text = await reader.ReadToEndAsync();
                                }
                            }
                        }
                    }
                }
                catch (Exception e)
                {
#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                    Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {e.Message}");
#else
                    _ = e; // 错误正文读不出来不影响状态码的传递。
#endif
                }

#if ENABLE_GAMEFRAMEX_WEB_RECEIVE_LOG
                Log.Debug($"Web Response: {webJsonData.URL} \n Header: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Header)} \n  Form: {GameFrameX.Runtime.Utility.Json.ToJson(webJsonData.Form)} \n Content: {(object)text ?? bytes}");
#endif
                if (webJsonData.UniTaskCompletionBytesSource != null)
                {
                    webJsonData.UniTaskCompletionBytesSource.SetResult(new WebBufferResult(webJsonData.UserData, bytes, status));
                }
                else
                {
                    webJsonData.UniTaskCompletionStringSource.SetResult(new WebStringResult(webJsonData.UserData, text, status));
                }
            }
        }

        /// <summary>
        /// 发送Get 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="queryString">请求参数</param>
        /// <param name="header">请求头</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> GetToBytes(string url, Dictionary<string, string> queryString, Dictionary<string, string> header, object userData = null)
        {
            var uniTaskCompletionSource = new TaskCompletionSource<WebBufferResult>();
            queryString = MergeQueryString(queryString);
            header = MergeHeader(header);
            url = UrlHandler(url, queryString);

            WebJsonData webJsonData = WebJsonData.Create(url, header, true, uniTaskCompletionSource, userData);
            m_WaitingNormalQueue.Enqueue(webJsonData);
            return uniTaskCompletionSource.Task;
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> PostToString(string url, Dictionary<string, object> from, object userData = null)
        {
            return PostToString(url, from, null, null, userData);
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> PostToBytes(string url, Dictionary<string, object> from, object userData = null)
        {
            return PostToBytes(url, from, null, null, userData);
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">表单请求参数</param>
        /// <param name="queryString">URl请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> PostToString(string url, Dictionary<string, object> from, Dictionary<string, string> queryString, object userData = null)
        {
            return PostToString(url, from, queryString, null, userData);
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">表单请求参数</param>
        /// <param name="queryString">URl请求参数</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> PostToBytes(string url, Dictionary<string, object> from, Dictionary<string, string> queryString, object userData = null)
        {
            return PostToBytes(url, from, queryString, null, userData);
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">表单请求参数</param>
        /// <param name="queryString">URl请求参数</param>
        /// <param name="header">请求头</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebStringResult> PostToString(string url, Dictionary<string, object> from, Dictionary<string, string> queryString, Dictionary<string, string> header, object userData = null)
        {
            var uniTaskCompletionSource = new TaskCompletionSource<WebStringResult>();
            from = MergeForm(from);
            queryString = MergeQueryString(queryString);
            header = MergeHeader(header);
            url = UrlHandler(url, queryString);

            WebJsonData webJsonData = WebJsonData.Create(url, header, from, uniTaskCompletionSource, userData);
            m_WaitingNormalQueue.Enqueue(webJsonData);
            return uniTaskCompletionSource.Task;
        }

        /// <summary>
        /// 发送Post 请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="from">表单请求参数</param>
        /// <param name="queryString">URl请求参数</param>
        /// <param name="header">请求头</param>
        /// <param name="userData">用户自定义数据</param>
        /// <returns></returns>
        [UnityEngine.Scripting.Preserve]
        public Task<WebBufferResult> PostToBytes(string url, Dictionary<string, object> from, Dictionary<string, string> queryString, Dictionary<string, string> header, object userData = null)
        {
            var uniTaskCompletionSource = new TaskCompletionSource<WebBufferResult>();
            from = MergeForm(from);
            queryString = MergeQueryString(queryString);
            header = MergeHeader(header);
            url = UrlHandler(url, queryString);
            WebJsonData webJsonData = WebJsonData.Create(url, header, from, uniTaskCompletionSource, userData);
            m_WaitingNormalQueue.Enqueue(webJsonData);
            return uniTaskCompletionSource.Task;
        }

        #region Base Data Management

        /// <summary>
        /// 添加基础表单数据
        /// </summary>
        /// <param name="key">表单键</param>
        /// <param name="value">表单值</param>
        [UnityEngine.Scripting.Preserve]
        public void AddBaseForm(string key, object value)
        {
            m_BaseForm[key] = value;
        }

        /// <summary>
        /// 移除基础表单数据
        /// </summary>
        /// <param name="key">表单键</param>
        [UnityEngine.Scripting.Preserve]
        public void RemoveBaseForm(string key)
        {
            if (m_BaseForm.ContainsKey(key))
            {
                m_BaseForm.Remove(key);
            }
        }

        /// <summary>
        /// 清空基础表单数据
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public void ClearBaseForm()
        {
            m_BaseForm.Clear();
        }

        /// <summary>
        /// 添加基础请求头数据
        /// </summary>
        /// <param name="key">请求头键</param>
        /// <param name="value">请求头值</param>
        [UnityEngine.Scripting.Preserve]
        public void AddBaseHeader(string key, string value)
        {
            m_BaseHeader[key] = value;
        }

        /// <summary>
        /// 移除基础请求头数据
        /// </summary>
        /// <param name="key">请求头键</param>
        [UnityEngine.Scripting.Preserve]
        public void RemoveBaseHeader(string key)
        {
            if (m_BaseHeader.ContainsKey(key))
            {
                m_BaseHeader.Remove(key);
            }
        }

        /// <summary>
        /// 清空基础请求头数据
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public void ClearBaseHeader()
        {
            m_BaseHeader.Clear();
        }

        /// <summary>
        /// 添加基础查询参数数据
        /// </summary>
        /// <param name="key">查询参数键</param>
        /// <param name="value">查询参数值</param>
        [UnityEngine.Scripting.Preserve]
        public void AddBaseQueryString(string key, string value)
        {
            m_BaseQueryString[key] = value;
        }

        /// <summary>
        /// 移除基础查询参数数据
        /// </summary>
        /// <param name="key">查询参数键</param>
        [UnityEngine.Scripting.Preserve]
        public void RemoveBaseQueryString(string key)
        {
            if (m_BaseQueryString.ContainsKey(key))
            {
                m_BaseQueryString.Remove(key);
            }
        }

        /// <summary>
        /// 清空基础查询参数数据
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public void ClearBaseQueryString()
        {
            m_BaseQueryString.Clear();
        }

        #endregion

        #region Data Merging

        /// <summary>
        /// 合并表单数据
        /// </summary>
        /// <param name="form">本次请求的表单数据</param>
        /// <returns>合并后的表单数据</returns>
        private Dictionary<string, object> MergeForm(Dictionary<string, object> form)
        {
            if (m_BaseForm.Count == 0)
            {
                return form;
            }

            // 复制基础数据
            var result = new Dictionary<string, object>(m_BaseForm);

            // 覆盖/添加外部数据
            if (form != null)
            {
                foreach (var kv in form)
                {
                    result[kv.Key] = kv.Value;
                }
            }

            return result;
        }

        /// <summary>
        /// 合并请求头数据
        /// </summary>
        /// <param name="header">本次请求的请求头数据</param>
        /// <returns>合并后的请求头数据</returns>
        private Dictionary<string, string> MergeHeader(Dictionary<string, string> header)
        {
            if (m_BaseHeader.Count == 0)
            {
                return header;
            }

            var result = new Dictionary<string, string>(m_BaseHeader);
            if (header != null)
            {
                foreach (var kv in header)
                {
                    result[kv.Key] = kv.Value;
                }
            }

            return result;
        }

        /// <summary>
        /// 合并查询参数数据
        /// </summary>
        /// <param name="queryString">本次请求的查询参数数据</param>
        /// <returns>合并后的查询参数数据</returns>
        private Dictionary<string, string> MergeQueryString(Dictionary<string, string> queryString)
        {
            if (m_BaseQueryString.Count == 0)
            {
                return queryString;
            }

            var result = new Dictionary<string, string>(m_BaseQueryString);
            if (queryString != null)
            {
                foreach (var kv in queryString)
                {
                    result[kv.Key] = kv.Value;
                }
            }

            return result;
        }

        #endregion

        /// <summary>
        /// URL 标准化
        /// </summary>
        /// <param name="url">原始URL</param>
        /// <param name="queryString">查询参数字典</param>
        /// <returns>标准化后的URL</returns>
        private string UrlHandler(string url, Dictionary<string, string> queryString)
        {
            m_StringBuilder.Clear();
            m_StringBuilder.Append((url));
            if (queryString != null && queryString.Count > 0)
            {
                if (!url.EndsWithFast("?"))
                {
                    m_StringBuilder.Append("?");
                }

                foreach (var kv in queryString)
                {
                    m_StringBuilder.AppendFormat("{0}={1}&", kv.Key, kv.Value);
                }

                url = m_StringBuilder.ToString(0, m_StringBuilder.Length - 1);
                m_StringBuilder.Clear();
            }

            return url;
        }
    }
}