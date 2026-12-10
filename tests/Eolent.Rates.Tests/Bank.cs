using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Eolent.Rates.Tests;

/// <summary>The sources, answered from a script: the handler in place of the network. It keeps the requests it got.</summary>
public sealed class Bank : HttpMessageHandler
{
    private Func<Uri, HttpResponseMessage> _answer = static uri => throw new InvalidOperationException("No answer was scripted for " + uri);

    public ConcurrentQueue<Uri> Calls { get; } = new();

    public static string Recorded(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Recorded", path));

    public static string Composed(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Composed", path));

    public void Answers(Func<Uri, HttpResponseMessage> answer) => _answer = answer;

    public void Answers(string body) => Answers(_ => Text(body));

    /// <summary>The ČNB list recorded for the date of the request.</summary>
    public void AnswersCnbRecordings() => Answers(uri =>
    {
        var date = uri.Query.Split("date=")[1].Split('.');
        return Text(Recorded($"cnb/{date[2]}-{date[1]}-{date[0]}.txt"));
    });

    public static HttpResponseMessage Text(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls.Enqueue(request.RequestUri!);
        return Task.FromResult(_answer(request.RequestUri!));
    }

    protected override void Dispose(bool disposing)
    {
        // The factory disposes handlers; the test keeps this one.
        base.Dispose(disposing);
    }

    public Uri[] Requests => Calls.ToArray();
}
