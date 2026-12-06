using System.Data;
using Microsoft.Data.SqlClient;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Exceptions;

namespace SportManagement.Services.Implements;

internal static class ServiceExecutionHelpers
{
    public static void ValidateId(
        Guid id,
        string parameterName,
        string message = "Identifier must not be empty.")
    {
        if (id == Guid.Empty)
            throw new ArgumentException(message, parameterName);
    }

    public static bool IsSqlServerDeadlock(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: 1205 })
                return true;
        }

        return false;
    }

    public static async Task<T> ExecuteSerializableTransactionAsync<T>(
        IUnitOfWork unitOfWork,
        Func<Task<T>> operation,
        string operationName)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(operation, IsolationLevel.Serializable);
        }
        catch (Exception exception)
        {
            if (IsSqlServerDeadlock(exception))
            {
                throw new ConcurrencyConflictException(
                    $"The {operationName} operation conflicted with another database transaction. Please retry the request.",
                    exception);
            }

            throw;
        }
    }

    public static async Task ExecuteSerializableTransactionAsync(
        IUnitOfWork unitOfWork,
        Func<Task> operation,
        string operationName)
    {
        await ExecuteSerializableTransactionAsync(
            unitOfWork,
            async () =>
            {
                await operation();
                return true;
            },
            operationName);
    }

    public static async Task<bool> TrySendNotificationAsync(
        ILogger logger,
        Func<Task> notification,
        string eventName,
        string entityName,
        Guid entityId,
        LogLevel failureLogLevel)
    {
        try
        {
            await notification();
            return true;
        }
        catch (Exception exception)
        {
            logger.Log(failureLogLevel, exception,
                "Failed to send the {EventName} notification for {EntityName} {EntityId}.",
                eventName, entityName, entityId);
            return false;
        }
    }
}
