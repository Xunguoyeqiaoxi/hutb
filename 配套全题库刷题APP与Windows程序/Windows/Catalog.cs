using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

public sealed class PaperEntry
{
    public string PaperId {get;set;}="";
    public string Course {get;set;}="";
    public string Title {get;set;}="";
    public string Path {get;set;}="";
}

// Private in-app metadata: direct practice remains the only student-facing route.
// The source name can be displayed as plain provenance, never as a clickable link.
public partial class MainWindow
{
    List<PaperEntry> papers=new();
    void LoadCatalog()
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("papers.json.gz");
        if(stream==null)throw new InvalidDataException("题目出处清单缺失");
        using var gzip=new GZipStream(stream,CompressionMode.Decompress);
        papers=JsonSerializer.Deserialize<List<PaperEntry>>(gzip,App.Json)??new();
        if(papers.Any(p=>string.IsNullOrWhiteSpace(p.PaperId))||papers.Select(p=>p.PaperId).Distinct().Count()!=papers.Count)
            throw new InvalidDataException("题目出处清单标识不唯一");
    }
    List<string> PaperQuestionIds(PaperEntry p)=>banks.SelectMany(b=>b.Questions)
       .Where(q=>q.PaperId==p.PaperId || (q.PaperId==""&&q.ChapterId==p.PaperId)
           || (q.PaperId==""&&q.SourcePath!=""&&q.SourcePath.Replace('\\','/')==p.Path.Replace('\\','/')))
       .Select(q=>q.Id).Distinct().ToList();
}