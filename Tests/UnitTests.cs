using System;
using System.Collections.Generic;
using GameFrameX.LitJSON.Runtime;
using GameFrameX.Runtime;
using GameFrameX.Web.Runtime;
using NUnit.Framework;

namespace GameFrameX.Web.Tests
{
    internal class UnitTests
    {
        private DateTime dateTime, dateTime1;

        [SetUp]
        public void Setup()
        {
            dateTime = DateTime.Now;
            dateTime1 = DateTime.Now.AddHours(1);
        }

        [Test]
        public void Test1()
        {
            Assert.That(dateTime1.Year, Is.EqualTo(dateTime.Year));
            Assert.That(dateTime1.Month, Is.EqualTo(dateTime.Month));
            Assert.That(dateTime1.Day, Is.EqualTo(dateTime.Day));
        }
    }

    internal class WebOptionsTests
    {
        [TearDown]
        public void TearDown()
        {
            GameFrameXOptions.Reset();
        }

        [Test]
        public void Ctor_ConsumesWebOptions_FromRegistry()
        {
            GameFrameXOptions.Reset();
            GameFrameXOptions.Configure(new WebOptions { Timeout = 42f });

            var manager = new WebManager();

            Assert.That(manager.Timeout, Is.EqualTo(42f), "模块首次实例化应消费 WebOptions.Timeout");
        }

        [Test]
        public void Ctor_UsesDefaultTimeout_WhenOptionsNotConfigured()
        {
            GameFrameXOptions.Reset();

            var manager = new WebManager();

            Assert.That(manager.Timeout, Is.EqualTo(5f), "未注入 Options 时应回落到与原序列化默认值同源的 5 秒");
        }
    }

    internal class HttpJsonResultHelperTests
    {
        private class SampleData
        {
            [JsonProperty("name")]
            public string Name { get; set; }
        }

        [Test]
        public void ToHttpJsonResultData_SuccessBody_ParsesData()
        {
            var result = "{\"code\":0,\"message\":\"ok\",\"data\":\"{\\\"name\\\":\\\"alpha\\\"}\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.True, "code 为 0 的约定响应应解析为成功");
            Assert.That(result.Data.Name, Is.EqualTo("alpha"));
        }

        [Test]
        public void ToHttpJsonResultData_BusinessErrorCode_ReturnsFailure()
        {
            var result = "{\"code\":1001,\"message\":\"参数错误\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(1001));
            Assert.That(result.Message, Is.EqualTo("参数错误"));
        }

        [Test]
        public void ToHttpJsonResultData_ProblemDetailsStatus500_ReturnsFailure()
        {
            var result = "{\"type\":\"about:blank\",\"title\":\"Internal Server Error\",\"status\":500}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False, "缺少 code 字段的 500 错误体不得被视为成功");
            Assert.That(result.Code, Is.EqualTo(500));
            Assert.That(result.Message, Is.EqualTo("Internal Server Error"));
        }

        [Test]
        public void ToHttpJsonResultData_LegacyStatusCode_ReturnsFailure()
        {
            var result = "{\"statusCode\":503,\"message\":\"Service Unavailable\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(503));
            Assert.That(result.Message, Is.EqualTo("Service Unavailable"));
        }

        [Test]
        public void ToHttpJsonResultData_SpringBootErrorBody_ReturnsFailure()
        {
            var result = "{\"timestamp\":\"2026-10-15T00:00:00Z\",\"status\":500,\"error\":\"Internal Server Error\",\"path\":\"/api\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(500));
            Assert.That(result.Message, Is.EqualTo("Internal Server Error"));
        }

        [Test]
        public void ToHttpJsonResultData_HtmlErrorPage_ReturnsFailureWith500()
        {
            var result = "<html><body>500 Internal Server Error</body></html>".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False, "非 JSON 错误页不得被视为成功");
            Assert.That(result.Code, Is.EqualTo(500));
            Assert.That(result.Message, Is.Not.Empty);
        }

        [Test]
        public void ToHttpJsonResultData_EmptyOrNullBody_ReturnsFailureWith500()
        {
            var empty = "".ToHttpJsonResultData<SampleData>();
            var nullBody = ((string)null).ToHttpJsonResultData<SampleData>();

            Assert.That(empty.IsSuccess, Is.False);
            Assert.That(empty.Code, Is.EqualTo(500));
            Assert.That(nullBody.IsSuccess, Is.False);
            Assert.That(nullBody.Code, Is.EqualTo(500));
        }

        [Test]
        public void ToHttpJsonResultData_JsonNullLiteral_ReturnsFailureWith500()
        {
            var result = "null".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(500));
        }

        [Test]
        public void ToHttpJsonResultData_StringStatusField_DoesNotBreakSuccess()
        {
            var result = "{\"status\":\"ok\",\"data\":\"{\\\"name\\\":\\\"beta\\\"}\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.True, "非数值 status 字段不应误判为服务器错误");
            Assert.That(result.Data.Name, Is.EqualTo("beta"));
        }

        [Test]
        public void ToHttpJsonResultData_ZeroStatusFields_StillSuccess()
        {
            var result = "{\"code\":0,\"status\":0,\"data\":\"{\\\"name\\\":\\\"gamma\\\"}\"}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.True, "status 为 0 时不得误判为服务器错误");
            Assert.That(result.Data.Name, Is.EqualTo("gamma"));
        }

        [Test]
        public void ToHttpJsonResultData_ObjectData_ParsesData()
        {
            var result = "{\"code\":0,\"message\":\"ok\",\"data\":{\"name\":\"alpha\"}}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.True, "data 为原生 JSON 对象（Foundation 直接序列化）时应解析为成功");
            Assert.That(result.Data.Name, Is.EqualTo("alpha"));
        }

        [Test]
        public void ToHttpJsonResultData_ArrayData_ParsesList()
        {
            var result = "{\"code\":0,\"data\":[{\"name\":\"alpha\"},{\"name\":\"beta\"}]}".ToHttpJsonResultData<List<SampleData>>();

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Data.Count, Is.EqualTo(2));
            Assert.That(result.Data[1].Name, Is.EqualTo("beta"));
        }

        [Test]
        public void ToHttpJsonResultData_NestedObjectData_PreservesValueTypes()
        {
            var result = "{\"code\":0,\"data\":{\"id\":\"o-1\",\"amount\":600,\"paid\":true,\"tags\":[\"a\",\"b\"],\"meta\":{\"enabled\":true}}}".ToHttpJsonResultData<OrderData>();

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Data.Id, Is.EqualTo("o-1"));
            Assert.That(result.Data.Amount, Is.EqualTo(600L));
            Assert.That(result.Data.Paid, Is.True);
            Assert.That(result.Data.Tags, Is.EqualTo(new List<string> { "a", "b" }));
            Assert.That((bool)result.Data.Meta["enabled"], Is.True);
        }

        [Test]
        public void ToHttpJsonResultData_NullOrMissingData_ReturnsDefaultInstance()
        {
            var nullData = "{\"code\":0,\"data\":null}".ToHttpJsonResultData<SampleData>();
            var missing = "{\"code\":0}".ToHttpJsonResultData<SampleData>();

            Assert.That(nullData.IsSuccess, Is.True);
            Assert.That(nullData.Data, Is.Not.Null);
            Assert.That(missing.IsSuccess, Is.True);
            Assert.That(missing.Data, Is.Not.Null);
        }

        [Test]
        public void ToHttpJsonResultData_ObjectDataOnBusinessError_KeepsBusinessCodeAndDropsData()
        {
            var result = "{\"code\":1001,\"message\":\"参数错误\",\"data\":{\"name\":\"alpha\"}}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(1001));
            Assert.That(result.Data, Is.Null);
        }

        [Test]
        public void ToHttpJsonResultData_ExtensionFields_AreCarried()
        {
            var result = "{\"code\":0,\"data\":{\"name\":\"alpha\"},\"trackId\":\"t-1\",\"errorCode\":\"CONCURRENCY.CONFLICT\",\"type\":\"warning\",\"extras\":{\"retryable\":false,\"retryAfter\":3}}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.TrackId, Is.EqualTo("t-1"));
            Assert.That(result.ErrorCode, Is.EqualTo("CONCURRENCY.CONFLICT"));
            Assert.That(result.Type, Is.EqualTo("warning"));
            Assert.That((bool)result.Extras["retryable"], Is.False);
            Assert.That((int)result.Extras["retryAfter"], Is.EqualTo(3));
        }

        [Test]
        public void ToHttpJsonResultData_ExtensionFieldsDefaultNull_WhenAbsent()
        {
            var result = "{\"code\":0,\"data\":{\"name\":\"alpha\"}}".ToHttpJsonResultData<SampleData>();

            Assert.That(result.TrackId, Is.Null);
            Assert.That(result.ErrorCode, Is.Null);
            Assert.That(result.Type, Is.Null);
            Assert.That(result.Extras, Is.Null);
            Assert.That(result.HttpStatusCode, Is.EqualTo(0), "仅由字符串正文构造时没有 HTTP 状态码");
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_CarriesHttpStatus()
        {
            var response = new WebStringResult(null, "{\"code\":0,\"data\":{\"name\":\"alpha\"}}", 200);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.HttpStatusCode, Is.EqualTo(200));
            Assert.That(result.Data.Name, Is.EqualTo("alpha"));
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_BusinessErrorOn401_KeepsBusinessCode()
        {
            var response = new WebStringResult(null, "{\"code\":20100003,\"message\":\"expired\"}", 401);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(20100003), "正文带业务码时保留业务码");
            Assert.That(result.HttpStatusCode, Is.EqualTo(401));
            Assert.That(result.Message, Is.EqualTo("expired"));
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_SuccessEnvelopeOn503_IsFailure()
        {
            var response = new WebStringResult(null, "{\"code\":0,\"data\":{\"name\":\"alpha\"}}", 503);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False, "HTTP 503 上的 code=0 信封不能当作成功");
            Assert.That(result.Code, Is.EqualTo(503));
            Assert.That(result.Data, Is.Null);
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_GatewayHtmlPage_UsesHttpStatus()
        {
            var response = new WebStringResult(null, "<html><body>502 Bad Gateway</body></html>", 502);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Code, Is.EqualTo(502), "非 JSON 错误页用真实 HTTP 状态码，不再固定为 500");
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_Empty503Body_UsesHttpStatus()
        {
            var response = new WebStringResult(null, "", 503);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.Code, Is.EqualTo(503));
            Assert.That(result.HttpStatusCode, Is.EqualTo(503));
        }

        [Test]
        public void ToHttpJsonResultData_FromWebStringResult_ProblemDetailsOn503_KeepsBodyStatus()
        {
            var response = new WebStringResult(null, "{\"type\":\"about:blank\",\"title\":\"Service Unavailable\",\"status\":503}", 503);
            var result = response.ToHttpJsonResultData<SampleData>();

            Assert.That(result.Code, Is.EqualTo(503));
            Assert.That(result.Message, Is.EqualTo("Service Unavailable"));
            Assert.That(result.HttpStatusCode, Is.EqualTo(503));
        }

        [Test]
        public void ToHttpJsonResultData_FromNullWebStringResult_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ((WebStringResult)null).ToHttpJsonResultData<SampleData>());
        }

        [Test]
        public void WebStringResult_TwoArgumentCtor_HasZeroStatus()
        {
            var result = new WebStringResult("user", "body");

            Assert.That(result.HttpStatusCode, Is.EqualTo(0));
            Assert.That(result.UserData, Is.EqualTo("user"));
            Assert.That(result.Result, Is.EqualTo("body"));
        }

        [Test]
        public void WebBufferResult_ThreeArgumentCtor_CarriesStatus()
        {
            var result = new WebBufferResult(null, new byte[] { 1, 2 }, 404);

            Assert.That(result.HttpStatusCode, Is.EqualTo(404));
            Assert.That(result.Result, Is.EqualTo(new byte[] { 1, 2 }));
        }

        [Test]
        public void HttpJsonResult_ToJson_RoundTripsObjectDataAndExtensionFields()
        {
            var shell = new HttpJsonResult
            {
                Code = 0,
                Data = new JsonData { ["name"] = "alpha" },
                TrackId = "t-1",
                Type = "success",
                Extras = new JsonData { ["retryAfter"] = 3 },
            };

            var roundTrip = JsonMapper.ToObject<HttpJsonResult>(shell.ToString());

            Assert.That(roundTrip.Code, Is.EqualTo(0));
            Assert.That((string)roundTrip.Data["name"], Is.EqualTo("alpha"));
            Assert.That(roundTrip.TrackId, Is.EqualTo("t-1"));
            Assert.That(roundTrip.Type, Is.EqualTo("success"));
            Assert.That((int)roundTrip.Extras["retryAfter"], Is.EqualTo(3));
        }

        private class OrderData
        {
            public string Id { get; set; }
            public long Amount { get; set; }
            public bool Paid { get; set; }
            public List<string> Tags { get; set; }
            public JsonData Meta { get; set; }
        }
    }
}