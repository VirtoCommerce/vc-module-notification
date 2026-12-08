using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Scriban.Runtime;

namespace VirtoCommerce.NotificationsModule.LiquidRenderer;

/// <summary>
/// Template output that throws <see cref="OutputLimitExceededException"/> once the text grows past the limit.
/// </summary>
public class LimitedStringBuilderOutput(int maxLength) : IScriptOutput
{
    private readonly StringBuilder _builder = new();

    public void Write(string text, int offset, int count)
    {
        if (maxLength > 0 && _builder.Length + count > maxLength)
        {
            throw new OutputLimitExceededException();
        }

        _builder.Append(text, offset, count);
    }

    public ValueTask WriteAsync(string text, int offset, int count, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Write(text, offset, count);
        return ValueTask.CompletedTask;
    }

    public override string ToString()
    {
        return _builder.ToString();
    }
}

public class OutputLimitExceededException : InvalidOperationException
{
    public OutputLimitExceededException()
        : base("The rendered template is longer than allowed.")
    {
    }
}
