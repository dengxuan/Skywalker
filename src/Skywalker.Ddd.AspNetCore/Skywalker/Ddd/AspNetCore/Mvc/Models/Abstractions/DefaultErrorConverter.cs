using System.Net;
using System.Text;
using Skywalker.Exceptions;

namespace Skywalker.Ddd.AspNetCore.Mvc.Models.Abstractions;

//TODO@Gordon: Localizer later
internal class DefaultErrorConverter(ResponseWrapperOptions options) : IExceptionToErrorConverter
{
    public IExceptionToErrorConverter? Next { set; private get; }

    public Error Convert(Exception exception)
    {
        var code = (exception as IHasErrorCode)?.Code ?? HttpStatusCode.InternalServerError.ToString();
        if (options.SendAllExceptionsToClients)
        {
            var detailBuilder = new StringBuilder();
            AddExceptionToDetails(exception, detailBuilder);
            return new Error(code, exception.Message, detailBuilder.ToString());
        }

        var message = exception is UserFriendlyException ? exception.Message : "Internal Server Error";
        return new Error(code, message);
    }

    private static void AddExceptionToDetails(Exception exception, StringBuilder detailBuilder)
    {
        //Exception Message
        detailBuilder.AppendLine(exception.GetType().Name + ": " + exception.Message);

        //Exception StackTrace
        if (!string.IsNullOrEmpty(exception.StackTrace))
        {
            detailBuilder.AppendLine("STACK TRACE: " + exception.StackTrace);
        }

        //Inner exception
        if (exception.InnerException != null)
        {
            AddExceptionToDetails(exception.InnerException, detailBuilder);
        }
    }
}
