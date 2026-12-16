using System.Linq.Expressions;
using ANDtrRecallReview.Models;
using ANDtrRecallReview.ViewModels;

namespace ANDtrRecallReview.Services;

/// <summary>
/// Builds one query for keyword search, filters, sorting and paging (US2, US3, US13, US14).
/// It works on any IQueryable, so Entity Framework runs it as SQL and the unit tests run it in memory.
/// </summary>
public class NoticeSearchService
{
    public const int PageSize = 20;

    public void Search(IQueryable<RecallNotice> notices, NoticeSearchViewModel model)
    {
        var query = Filter(notices, model);

        model.PageSize = PageSize;
        model.TotalCount = query.Count();
        model.TotalPages = Math.Max(1, (int)Math.Ceiling(model.TotalCount / (double)PageSize));
        model.Page = Math.Clamp(model.Page, 1, model.TotalPages);

        model.Results = Order(query, model)
            .Skip((model.Page - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    /// <summary>Applies the keyword search and all filters (no sorting or paging).</summary>
    public IQueryable<RecallNotice> Filter(IQueryable<RecallNotice> query, NoticeSearchViewModel model)
    {
        // Keyword search: every word must match at least one text field.
        foreach (var term in Terms(model.Q))
        {
            var variants = model.Smart ? SynonymMap.Expand(term) : new[] { term };
            Expression<Func<RecallNotice, bool>>? anyVariant = null;
            foreach (var v in variants)
            {
                anyVariant = anyVariant is null ? Matches(v) : Or(anyVariant, Matches(v));
            }
            query = query.Where(anyVariant!);
        }

        if (!string.IsNullOrWhiteSpace(model.Code))
        {
            var code = model.Code.Trim().ToUpperInvariant();
            query = query.Where(n => n.Code == code);
        }

        if (model.Classes.Count > 0)
        {
            var classes = model.Classes.ToArray();
            Expression<Func<RecallNotice, bool>>? anyClass = null;
            foreach (var c in classes)
            {
                var value = c;
                Expression<Func<RecallNotice, bool>> one = n => n.RecallClass == value;
                anyClass = anyClass is null ? one : Or(anyClass, one);
            }
            query = query.Where(anyClass!);
        }

        if (model.FirmId.HasValue)
        {
            var firmId = model.FirmId.Value;
            query = query.Where(n => n.FirmId == firmId);
        }

        if (model.From.HasValue)
        {
            var from = model.From.Value.Date;
            query = query.Where(n => n.ClassificationDate >= from);
        }

        if (model.To.HasValue)
        {
            var to = model.To.Value.Date;
            query = query.Where(n => n.ClassificationDate <= to);
        }

        query = model.Status switch
        {
            "open" => query.Where(n => n.TerminationDate == null),
            "terminated" => query.Where(n => n.TerminationDate != null),
            _ => query
        };

        return query;
    }

    private static IQueryable<RecallNotice> Order(IQueryable<RecallNotice> query, NoticeSearchViewModel model)
    {
        var terms = Terms(model.Q).ToList();
        if (model.Sort == "relevance" && model.Smart && terms.Count > 0)
        {
            var score = Score(terms);
            return query.OrderByDescending(score).ThenByDescending(n => n.ClassificationDate)
                .ThenBy(n => n.NoticeId);
        }

        return model.Sort switch
        {
            "oldest" => query.OrderBy(n => n.ClassificationDate).ThenBy(n => n.RecallNumber).ThenBy(n => n.NoticeId),
            "class" => query.OrderBy(n => n.RecallClass).ThenByDescending(n => n.ClassificationDate).ThenBy(n => n.NoticeId),
            "recall" => query.OrderBy(n => n.RecallNumber).ThenBy(n => n.NoticeId),
            _ => query.OrderByDescending(n => n.ClassificationDate).ThenBy(n => n.RecallNumber).ThenBy(n => n.NoticeId)
        };
    }

    /// <summary>Splits the search text into lower-case words.</summary>
    public static IEnumerable<string> Terms(string? text) =>
        (text ?? "").ToLowerInvariant()
            .Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Distinct();

    /// <summary>True when the word appears in any searchable text field (case-insensitive).</summary>
    private static Expression<Func<RecallNotice, bool>> Matches(string v) =>
        n => n.RecallNumber.ToLower().Contains(v)
             || (n.TradeName ?? "").ToLower().Contains(v)
             || n.ProductDescription.ToLower().Contains(v)
             || n.RecallReason.ToLower().Contains(v)
             || n.Firm!.FirmName.ToLower().Contains(v);

    /// <summary>
    /// Relevance score for smart search: an exact recall number scores highest,
    /// then a match in the trade name, the firm, the recall reason and the description.
    /// </summary>
    private static Expression<Func<RecallNotice, int>> Score(IEnumerable<string> terms)
    {
        Expression<Func<RecallNotice, int>>? total = null;
        foreach (var term in terms)
        {
            foreach (var v in SynonymMap.Expand(term))
            {
                Expression<Func<RecallNotice, int>> one = n =>
                    (n.RecallNumber.ToLower() == v ? 100 : 0)
                    + ((n.TradeName ?? "").ToLower().Contains(v) ? 10 : 0)
                    + (n.Firm!.FirmName.ToLower().Contains(v) ? 6 : 0)
                    + (n.RecallReason.ToLower().Contains(v) ? 4 : 0)
                    + (n.ProductDescription.ToLower().Contains(v) ? 2 : 0);
                total = total is null ? one : Combine(total, one, Expression.Add);
            }
        }
        return total!;
    }

    private static Expression<Func<T, bool>> Or<T>(Expression<Func<T, bool>> a, Expression<Func<T, bool>> b) =>
        Combine(a, b, Expression.OrElse);

    /// <summary>Joins two lambdas into one, re-using a single parameter so EF Core can translate it.</summary>
    private static Expression<Func<T, TResult>> Combine<T, TResult>(
        Expression<Func<T, TResult>> a,
        Expression<Func<T, TResult>> b,
        Func<Expression, Expression, BinaryExpression> join)
    {
        var p = a.Parameters[0];
        var bBody = new ReplaceParameter(b.Parameters[0], p).Visit(b.Body);
        return Expression.Lambda<Func<T, TResult>>(join(a.Body, bBody), p);
    }

    private sealed class ReplaceParameter : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;

        public ReplaceParameter(ParameterExpression from, ParameterExpression to)
        {
            _from = from;
            _to = to;
        }

        protected override Expression VisitParameter(ParameterExpression node) =>
            node == _from ? _to : base.VisitParameter(node);
    }
}
