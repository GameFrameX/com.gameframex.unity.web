using GameFrameX.LitJSON.Runtime;

namespace GameFrameX.Web.Runtime
{
    /// <summary>
    /// HTTP网页请求的消息响应结构（统一信封的外壳）。
    /// 与 Foundation HttpJsonResultData&lt;T&gt; 的线缆契约一致：code、message、data 为核心字段，
    /// trackId、errorCode、type、extras 为可选扩展字段，服务端未返回时为 null。
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class HttpJsonResult
    {
        /// <summary>
        /// 响应码0 为成功
        /// </summary>
        [JsonProperty("code")]
        [UnityEngine.Scripting.Preserve]
        public int Code { get; set; }

        /// <summary>
        /// 响应消息
        /// </summary>
        [JsonProperty("message")]
        [UnityEngine.Scripting.Preserve]
        public string Message { get; set; }

        /// <summary>
        /// 响应数据.
        /// Foundation 直接序列化 HttpJsonResultData&lt;T&gt; 时是 JSON 对象或数组；
        /// 旧版（2.8.x）契约会把 data 再序列化一次写成 JSON 字符串。两种形态都保留原样，由 HttpJsonResultHelper 读取。
        /// </summary>
        [JsonProperty("data")]
        [UnityEngine.Scripting.Preserve]
        public JsonData Data { get; set; }

        /// <summary>
        /// 链路追踪标识（TrackId），用于把一次请求的响应与服务端日志关联起来；服务端未启用追踪时为 null。
        /// </summary>
        [JsonProperty("trackId")]
        [UnityEngine.Scripting.Preserve]
        public string TrackId { get; set; }

        /// <summary>
        /// 稳定业务错误码，与 Code 正交；失败时承载具体业务原因，成功时为 null。
        /// </summary>
        [JsonProperty("errorCode")]
        [UnityEngine.Scripting.Preserve]
        public string ErrorCode { get; set; }

        /// <summary>
        /// 响应类型，补充 Code 无法表达的状态语义，如 success、warning、error。
        /// </summary>
        [JsonProperty("type")]
        [UnityEngine.Scripting.Preserve]
        public string Type { get; set; }

        /// <summary>
        /// 附加数据，承载主数据之外的额外元信息；服务端未返回时为 null。
        /// </summary>
        [JsonProperty("extras")]
        [UnityEngine.Scripting.Preserve]
        public JsonData Extras { get; set; }

        public override string ToString()
        {
            return JsonMapper.ToJson(this);
        }
    }
}