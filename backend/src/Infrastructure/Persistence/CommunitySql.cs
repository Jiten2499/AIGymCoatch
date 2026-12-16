using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

[assembly: InternalsVisibleTo("LifeFitAI.Application.Tests")]

namespace LifeFitAI.Infrastructure.Persistence;

internal static class CommunitySql
{
    public static bool OlderThan(DateTime stamp, Guid key, DateTime cursorStamp, Guid cursorKey) =>
        stamp < cursorStamp || (stamp == cursorStamp && key.CompareTo(cursorKey) < 0);

    public static void Configure(ModelBuilder modelBuilder)
    {
        var method = typeof(CommunitySql).GetMethod(nameof(OlderThan), [typeof(DateTime), typeof(Guid), typeof(DateTime), typeof(Guid)])!;
        modelBuilder.HasDbFunction(method).HasTranslation(Translate);
    }

    private static SqlExpression Translate(IReadOnlyList<SqlExpression> args)
    {
        var olderTime = Compare(ExpressionType.LessThan, args[0], args[2], args[0].TypeMapping);
        var sameTime = Compare(ExpressionType.Equal, args[0], args[2], args[0].TypeMapping);
        var olderKey = Compare(ExpressionType.LessThan, args[1], args[3], args[1].TypeMapping);
        var tie = new SqlBinaryExpression(ExpressionType.AndAlso, sameTime, olderKey, typeof(bool), args[0].TypeMapping);
        return new SqlBinaryExpression(ExpressionType.OrElse, olderTime, tie, typeof(bool), args[0].TypeMapping);
    }

    private static SqlBinaryExpression Compare(ExpressionType operation, SqlExpression left, SqlExpression right, Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping? mapping) =>
        new(operation, left, right, typeof(bool), mapping);
}
