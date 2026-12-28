namespace GameFrameX.Web.Runtime
{
    /// <summary>
    /// Web字符串请求结果类，用于封装HTTP请求返回的字符串数据。
    /// 服务器返回了 HTTP 应答（包括 4xx/5xx）时都作为结果返回，不作为传输异常抛出：
    /// HttpStatusCode 携带状态码，Result 为服务器正文，由调用方按业务判断。
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class WebStringResult
    {
        /// <summary>
        /// 初始化Web字符串请求结果（没有 HTTP 状态码信息，HttpStatusCode 为 0）
        /// </summary>
        /// <param name="userData">用户自定义数据</param>
        /// <param name="result">请求返回的字符串结果</param>
        [UnityEngine.Scripting.Preserve]
        public WebStringResult(object userData, string result)
            : this(userData, result, 0)
        {
        }

        /// <summary>
        /// 初始化Web字符串请求结果
        /// </summary>
        /// <param name="userData">用户自定义数据</param>
        /// <param name="result">请求返回的字符串结果</param>
        /// <param name="httpStatusCode">服务器返回的 HTTP 状态码；没有拿到应答时为 0</param>
        [UnityEngine.Scripting.Preserve]
        public WebStringResult(object userData, string result, long httpStatusCode)
        {
            UserData = userData;
            Result = result;
            HttpStatusCode = httpStatusCode;
        }

        /// <summary>
        /// 获取请求返回的字符串结果
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public string Result { get; }

        /// <summary>
        /// 获取用户自定义数据，在请求时传入的数据会原样返回
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public object UserData { get; }

        /// <summary>
        /// 获取服务器返回的 HTTP 状态码（200、401、503 等）；没有拿到应答时为 0。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public long HttpStatusCode { get; }

        /// <summary>
        /// 将请求结果转换为字符串表示形式
        /// </summary>
        /// <returns>返回格式化的结果字符串</returns>
        public override string ToString()
        {
            return $"[Result]:{Result}";
        }
    }
}
