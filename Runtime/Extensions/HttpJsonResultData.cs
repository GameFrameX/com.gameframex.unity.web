using GameFrameX.LitJSON.Runtime;

namespace GameFrameX.Web.Runtime
{
    /// <summary>
    /// 消息返回统一结构
    /// 该类用于封装HTTP请求的返回结果，提供统一的结构以便于处理和解析响应数据。
    /// </summary>
    /// <typeparam name="T">消息类型，表示返回的数据对象的类型。</typeparam>
    public sealed class HttpJsonResultData<T>
    {
        /// <summary>
        /// 是否成功
        /// 表示请求是否成功执行，成功为true，失败为false。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public bool IsSuccess { get; set; } = false;

        /// <summary>
        /// 响应码
        /// 表示请求的处理结果，为0表示成功，其他值表示不同的错误类型。
        /// 响应体不是约定信封时取 HTTP 状态码（如 502、503），没有状态码信息时固定为 500。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public int Code { get; set; }

        /// <summary>
        /// 响应消息
        /// 请求失败时为服务端返回的错误消息（如 HTTP 500 错误体的 message/error/title）；
        /// 请求成功时为服务端返回的原始消息，可能为空。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public string Message { get; set; }

        /// <summary>
        /// 数据对象
        /// 包含请求成功时返回的数据，类型为T。
        /// 如果请求失败，可能为默认值或null。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public T Data { get; set; }

        /// <summary>
        /// 传输层 HTTP 状态码
        /// 由 WebStringResult / WebBufferResult 带入；直接用字符串正文构造结果时没有状态信息，为 0。
        /// HTTP 4xx/5xx 不再作为传输异常抛出，调用方按此字段与 Code 一起判断。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public long HttpStatusCode { get; set; }

        /// <summary>
        /// 链路追踪标识（TrackId），用于把一次请求的响应与服务端日志关联起来；服务端未返回时为 null。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public string TrackId { get; set; }

        /// <summary>
        /// 稳定业务错误码，与 Code 正交；失败时承载具体业务原因，成功时为 null。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public string ErrorCode { get; set; }

        /// <summary>
        /// 响应类型，补充 Code 无法表达的状态语义，如 success、warning、error。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public string Type { get; set; }

        /// <summary>
        /// 附加数据，承载主数据之外的额外元信息；服务端未返回时为 null。
        /// </summary>
        [UnityEngine.Scripting.Preserve]
        public JsonData Extras { get; set; }
    }
}