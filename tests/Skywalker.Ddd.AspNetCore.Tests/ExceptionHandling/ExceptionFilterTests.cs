using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Skywalker.Ddd.AspNetCore.Mvc;
using Skywalker.Ddd.AspNetCore.Mvc.Filters;
using Skywalker.Ddd.AspNetCore.Mvc.Models.Abstractions;
using Skywalker.Exceptions;
using Xunit;

namespace Skywalker.Ddd.AspNetCore.Tests.ExceptionHandling;

public class ExceptionFilterTests
{
    [Theory]
    [InlineData("FaLsE", 400, "Skywalker:Validation")]
    [InlineData("false", 401, "InternalServerError")]
    [InlineData("false", 403, "Skywalker:Authorization")]
    [InlineData("false", 404, "Skywalker:EntityNotFound")]
    [InlineData("false", 500, "InternalServerError")]
    public void OnException_WrappingDisabled_ReturnsRawErrorAndStatus(string header, int status, string code)
    {
        Exception exception = status switch
        {
            400 => new SkywalkerValidationException("private"),
            401 => new UnauthorizedAccessException("private"),
            403 => new AuthorizationException("private"),
            404 => new EntityNotFoundException("private"),
            _ => new InvalidOperationException("private")
        };

        var context = ApplyFilter(exception, header);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(status, result.StatusCode);
        Assert.False(context.HttpContext.Response.Headers.ContainsKey("x-wrap-result"));
        var error = Assert.IsType<Error>(result.Value);
        Assert.Equal(code, error.Code);
        Assert.DoesNotContain("private", error.Message);
        Assert.Null(error.Details);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true, "true")]
    [InlineData(HttpStatusCode.Forbidden, true, null)]
    [InlineData(HttpStatusCode.BadRequest, false, null)]
    public void OnException_Wrapped_SetsAuthorizationFlag(HttpStatusCode status, bool unauthorized, string? header)
    {
        var context = ApplyFilter(new StatusException(status), header);

        var result = Assert.IsType<ObjectResult>(context.Result);
        var response = Assert.IsType<AjaxResponse>(result.Value);
        Assert.False(response.Success);
        Assert.Equal(unauthorized, response.UnAuthorizedRequest);
        Assert.Equal(StatusCodes.Status200OK, context.HttpContext.Response.StatusCode);
        Assert.Equal(bool.TrueString, context.HttpContext.Response.Headers["x-wrap-result"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildForException_PreservesBusinessCodeWithoutChangingDetailPolicy(bool sendDetails)
    {
        var builder = new ErrorBuilder(new ResponseWrapperOptions { SendAllExceptionsToClients = sendDetails });
        var error = builder.BuildForException(new AuthorizationException("private", "Orders:Denied"));

        Assert.Equal("Orders:Denied", error.Code);
        Assert.Equal(sendDetails ? "private" : "Internal Server Error", error.Message);
        Assert.Equal(sendDetails, error.Details != null);
    }

    [Fact]
    public void BuildForException_KeepsFriendlyMessagesAndMasksUnexpectedErrors()
    {
        var builder = new ErrorBuilder(new ResponseWrapperOptions());
        var friendly = builder.BuildForException(new UserFriendlyException("Orders:Invalid", "Invalid order"));
        var unexpected = builder.BuildForException(new InvalidOperationException("private"));

        Assert.Equal("Orders:Invalid", friendly.Code);
        Assert.Equal("Invalid order", friendly.Message);
        Assert.Equal("InternalServerError", unexpected.Code);
        Assert.Equal("Internal Server Error", unexpected.Message);
        Assert.Null(unexpected.Details);
    }

    private static ExceptionContext ApplyFilter(Exception exception, string? wrapHeader = null)
    {
        var http = new DefaultHttpContext();
        if (wrapHeader != null)
        {
            http.Request.Headers["x-wrap-result"] = wrapHeader;
        }
        var action = new ControllerActionDescriptor { MethodInfo = typeof(Controller).GetMethod(nameof(Controller.Index))! };
        var context = new ExceptionContext(new ActionContext(http, new RouteData(), action), new List<IFilterMetadata>())
        {
            Exception = exception
        };
        var options = new ResponseWrapperOptions();
        var filter = new ExceptionFilter(new ErrorBuilder(options), options, NullLogger<ExceptionFilter>.Instance);
        filter.OnException(context);
        return context;
    }

    private sealed class Controller
    {
        public object Index() => new();
    }

    private sealed class StatusException(HttpStatusCode status) : Exception, IHasHttpStatusCode
    {
        public HttpStatusCode HttpStatusCode => status;
    }
}
