namespace GameFrameX.Web.Runtime
{
    /// <summary>
    /// Web字节请求结果类，用于封装HTTP请求返回的字节数组。
    /// 服务器返回了 HTTP 应答（包括 4xx/5xx）时都作为结果返回，不作为传输异常抛出：
    /// HttpStatusCode 携带状态码，Result 为服务器正文的原始字节。
    /// </summary>
    public sealed class WebBufferResult
    {
        /// <summary>
        /// 初始化Web字节请求结果（没有 HTTP 状态码信息，HttpStatusCode 为 0）
        /// </summary>
        /// <param name="userData">用户自定义数据</param>
        /// <param name="result">请求返回的字节结果</param>
        [UnityEngine.Scripting.Preserve]
        public WebBufferResult(object userData, byte[] result)
            : this(userData, result, 0)
        {
        }

        /// <summary>
        /// 初始化Web字节请求结果
        /// </summary>
        /// <param name="userData">用户自定义数据</param>
        /// <param name="result">请求返回的字节结果</param>
        /// <param name="httpStatusCode">服务器返回的 HTTP 状态码；没有拿到应答时为 0</param>
        [UnityEngine.Scripting.Preserve]
        public WebBufferResult(object userData, byte[] result, long httpStatusCode)
        {
            UserData = userData;
            Result = result;
            HttpStatusCode = httpStatusCode;
        }

        /// <summary>
        /// 请求结果
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public byte[] Result { get; }

        /// <summary>
        /// 用户自定义数据
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public object UserData { get; }

        /// <summary>
        /// 服务器返回的 HTTP 状态码（200、401、503 等）；没有拿到应答时为 0。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public long HttpStatusCode { get; }
    }
}
