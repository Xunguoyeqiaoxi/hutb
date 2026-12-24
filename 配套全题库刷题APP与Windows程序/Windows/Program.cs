using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text;
using System.Linq;

public class Option {public string Key{get;set;}="";public string Text{get;set;}="";}
public class Pic {public string DataUrl{get;set;}="";}
public class Chapter {public string Id{get;set;}="";public string Title{get;set;}="";}
public class Q {public bool? RequiresReview{get;set;}public string ImageReviewStatus{get;set;}="";public string ImageReviewNote{get;set;}="";public bool? AutoGradeAllowed{get;set;}public string AnswerLabel{get;set;}="";public string PaperId{get;set;}="";public string SourcePath{get;set;}="";public string Id{get;set;}="";public string Type{get;set;}="";public string Question{get;set;}="";public List<Option> Options{get;set;}=new();public List<string> Answer{get;set;}=new();public List<string> AnswerText{get;set;}=new();public string Analysis{get;set;}="";public string Source{get;set;}="";public string ChapterId{get;set;}="";public string Category{get;set;}="";public string AnswerStatus{get;set;}="";public string AnswerProvenance{get;set;}="";public string ReviewStatus{get;set;}="";public List<Pic> Images{get;set;}=new();}
public class Bank {public string Id{get;set;}="";public string Name{get;set;}="";public List<Chapter> Chapters{get;set;}=new();public List<Q> Questions{get;set;}=new();}
public class Attempt {public int N{get;set;}public int Right{get;set;}public bool Last{get;set;}}
public class Result {public List<string> Chosen{get;set;}=new();public string Text{get;set;}="";public bool? Correct{get;set;}}
public class Round {public List<string> Ids{get;set;}=new();public int Index{get;set;}public string Title{get;set;}="";public string Kind{get;set;}="";public string From{get;set;}="home";public string BankId{get;set;}="";public Dictionary<string,Result> Results{get;set;}=new();public Dictionary<string,Result> Drafts{get;set;}=new();}
public class Progress {public Dictionary<string,Attempt> Answers{get;set;}=new();public HashSet<string> Fav{get;set;}=new();public Round? Round{get;set;}}
public class App:Application{
 public static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true};
 [STAThread] public static void Main(string[] args){
  using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("banks.json.gz")!;
  using var gz=new GZipStream(stream,CompressionMode.Decompress);
  var banks=JsonSerializer.Deserialize<List<Bank>>(gz,Json)??new();
  if(args.Contains("--self-test")){var all=banks.SelectMany(b=>b.Questions).ToList();if(banks.Any(b=>string.IsNullOrWhiteSpace(b.Id)||b.Questions.Count==0)||banks.Select(b=>b.Id).Distinct().Count()!=banks.Count||all.Any(q=>string.IsNullOrWhiteSpace(q.Id)||string.IsNullOrWhiteSpace(q.Question))||all.Select(q=>q.Id).Distinct().Count()!=all.Count)Environment.Exit(2); File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"self-test.txt"),string.Join(";",banks.Select(b=>$"{b.Name}:{b.Questions.Count}")),Encoding.UTF8);return;}
  var app=new App();var w=new MainWindow(banks,args.Contains("--qa"));app.Run(w);
 }
}
public partial class MainWindow:Window{
 readonly List<Bank> banks; readonly Dictionary<string,(Bank b,Q q)> items;
 readonly string path; Progress data; Round? round; Bank? bank; string view="home", mode="all", chapter="", listFilter="", reviewMode="all";
 HashSet<string> selected=new(); string typed=""; int listPage=0; readonly bool qa;
 readonly Grid shell=new();readonly StackPanel rail=new();readonly Grid content=new();StackPanel surface=new();ScrollViewer scroller=new();
 TextBox? answerBox,limitBox; readonly Dictionary<string,Button> nav=new();
 static readonly Brush Paper=BrushOf("#F6F2E9"), Card=BrushOf("#FFFDF8"), Ink=BrushOf("#202C29"), Muted=BrushOf("#6D7771"), Line=BrushOf("#E2DED0"), Green=BrushOf("#306552"), Soft=BrushOf("#E1EBDD"), Red=BrushOf("#A34332"), Amber=BrushOf("#A16021"), LightAmber=BrushOf("#F5E7CD");
 static Brush BrushOf(string c)=>(Brush)new BrushConverter().ConvertFromString(c)!;
 static readonly Dictionary<string,string> Labels=new(){["single"]="单选",["multiple"]="多选",["judge"]="判断",["short"]="简答",["blank"]="填空",["cloze"]="完形填空",["calculation"]="计算",["programming"]="编程",["essay"]="论述",["translation"]="翻译",["term"]="名词解释",["analysis"]="分析",["case"]="案例"};
 static readonly Regex InlineImage=new(@"!\[[^\]]*\]\(((?:data:image/(?:png|jpe?g|webp|gif|bmp);base64,[A-Za-z0-9+/=]+|hutbimg:[a-f0-9]{64}))\)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex ValidImage=new(@"^(?:data:image/(?:png|jpe?g|webp|gif|bmp);base64,[A-Za-z0-9+/=]+|hutbimg:[a-f0-9]{64})$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 public MainWindow(List<Bank> b,bool test){
  banks=b;qa=test;if(qa){ShowActivated=false;ShowInTaskbar=false;}items=b.SelectMany(x=>x.Questions.Select(q=>(b:x,q))).ToDictionary(x=>x.q.Id);
  var dir=qa?AppContext.BaseDirectory:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HutbStudyPublic","Progress");Directory.CreateDirectory(dir);path=Path.Combine(dir,qa?"qa-progress.json":"学习记录.json");
  try{data=File.Exists(path)?JsonSerializer.Deserialize<Progress>(File.ReadAllText(path),App.Json)??new():new();if(!qa&&!File.Exists(path)){var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HutbStudyReview","Progress","学习记录.json");if(File.Exists(legacy)){var old=JsonSerializer.Deserialize<Progress>(File.ReadAllText(legacy),App.Json);if(old!=null){data=old;Save();}}}}catch{data=new();}
  LoadCatalog();Title="HUTB期末复习"; Width=1120;Height=860;MinWidth=760;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paper;FontFamily=new FontFamily("Microsoft YaHei UI");Foreground=Ink;
  try{Icon=new BitmapImage(new Uri("pack://application:,,,/assets/icon.png"));}catch{}
  shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(224)});shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  var side=new Border{Background=Card,BorderBrush=Line,BorderThickness=new Thickness(0,0,1,0),Padding=new Thickness(20,25,16,20),Child=rail};Grid.SetColumn(side,0);shell.Children.Add(side);Grid.SetColumn(content,1);shell.Children.Add(content);Content=shell;
  var mark=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,17)};
  try{mark.Children.Add(new Image{Source=Icon,Width=38,Height=38,Margin=new Thickness(0,0,10,0)});}catch{}
  var brand=new StackPanel();brand.Children.Add(T("HUTB期末复习",17,true));brand.Children.Add(T("",10,false,Muted));mark.Children.Add(brand);rail.Children.Add(mark);
  rail.Children.Add(T("",11,true,Muted,new Thickness(8,8,0,8)));
  foreach(var pair in new[]{("home","⌂    题库"),("wrong","↺    错题本"),("fav","☆    收藏夹"),("stats","▥    学习进度")}){var button=Btn(pair.Item2,()=>Go(pair.Item1),false);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Padding=new Thickness(12,12,8,12);button.Margin=new Thickness(0,3,0,3);rail.Children.Add(button);nav[pair.Item1]=button;}
  rail.Children.Add(T("",11,false,Muted,new Thickness(7,28,0,0)));
  PreviewKeyDown+=HandleKey;Closing+=(s,e)=>{if(round!=null&&view=="quiz")DraftAndSave();};
  Go("home");
  if(qa)Loaded+=(s,e)=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(RunQA));
 }
 static TextBlock T(string x,double size=15,bool bold=false,Brush? color=null,Thickness? margin=null){return new TextBlock{Text=x,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=color??Ink,TextWrapping=TextWrapping.Wrap,Margin=margin??new Thickness(0)};}
 static Border Box(UIElement child,Brush? fill=null,Thickness? padding=null,CornerRadius? corner=null,Brush? stroke=null){return new Border{Background=fill??Card,BorderBrush=stroke??Line,BorderThickness=new Thickness(1),CornerRadius=corner??new CornerRadius(13),Padding=padding??new Thickness(17),Child=child,Margin=new Thickness(0,0,0,12)};}
 static Button Btn(string text,Action click,bool primary=true,Brush? fill=null,Brush? color=null){var button=new Button{Content=T(text,14,true,color??(primary?Brushes.White:Green)),Background=fill??(primary?Green:Soft),BorderThickness=new Thickness(0),Padding=new Thickness(17,10,17,10),MinHeight=42,Cursor=Cursors.Hand,Margin=new Thickness(0,0,8,0),HorizontalContentAlignment=HorizontalAlignment.Center};
  var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetBinding(FrameworkElement.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});cp.SetBinding(FrameworkElement.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(cp);template.VisualTree=border;button.Template=template;button.Click+=(s,e)=>click();return button;}
 static StackPanel V()=>new(){Orientation=Orientation.Vertical};
 static WrapPanel H()=>new(){Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,12)};
 static void Add(Panel p,params UIElement[] a){foreach(var x in a)p.Children.Add(x);}
 static ProgressBar Bar(double n,Brush? foreground=null){return new ProgressBar{Minimum=0,Maximum=100,Value=Math.Clamp(n,0,100),Foreground=foreground??Green,Background=Soft,Height=7,BorderThickness=new Thickness(0),Margin=new Thickness(0,9,0,5)};}
 static string Type(Q q)=>Labels.TryGetValue(q.Type,out var t)?t:q.Type;
 static bool IsObjective(Q q)=>q.Type is "single" or "multiple" or "judge";
 static bool MatchQuestionType(Q q,string m)=>m=="all"||m=="objective"&&IsObjective(q)||m=="subjective"&&!IsObjective(q)||m==q.Type;
 IEnumerable<(string,string)> TypeFilters()=>new[]{("all","全部"),("objective","客观题"),("subjective","主观题")}.Concat(Labels.Where(x=>items.Values.Any(v=>v.q.Type==x.Key)).Select(x=>(x.Key,x.Value)));
 static string State(Q q,Bank b){
  if(q.Answer.Count==0||q.AnswerStatus.Equals("missing",StringComparison.OrdinalIgnoreCase))return "missing";
  if(q.ReviewStatus=="needs_review"||Regex.IsMatch(q.AnswerStatus+" "+q.AnswerProvenance,"ai-reference|推导|冲突|待核",RegexOptions.IgnoreCase))return "ref";
  return q.AnswerStatus is "source" or "source-provided"?"source":"ref";
 }
 static string Tag(Q q,Bank b)=>q.AnswerLabel!=""?q.AnswerLabel:State(q,b) switch{"missing"=>"暂无可靠答案","ref"=>"参考答案（非官方）",_=>"资料所附答案（非校方认证）"};
 static bool CanAutoGrade(Q q,Bank b)=>State(q,b)=="source" && q.AutoGradeAllowed==true && q.RequiresReview!=true && q.Type is "single" or "multiple" or "judge";
 static bool Same(IEnumerable<string> a,IEnumerable<string> b)=>a.OrderBy(x=>x).SequenceEqual(b.OrderBy(x=>x));
 bool Save(){try{File.WriteAllText(path+".tmp",JsonSerializer.Serialize(data,App.Json),Encoding.UTF8);File.Move(path+".tmp",path,true);return true;}catch(Exception e){MessageBox.Show("无法保存复习进度："+e.Message);return false;}}
 void Go(string v){if(v!="quiz"&&view=="quiz"&&round!=null)DraftAndSave();view=v;foreach(var x in nav){x.Value.Background=x.Key==v||v=="bank"&&x.Key=="home"?Soft:Card;};
  content.Children.Clear();content.RowDefinitions.Clear();content.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  surface=V();surface.MaxWidth=960;surface.Margin=new Thickness(34,25,34,25);scroller=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=surface};content.Children.Add(scroller);answerBox=null;limitBox=null;
  switch(v){case "home":Home();break;case "bank":BankPage();break;case "quiz":Quiz();break;case "wrong":case "fav":ListPage();break;case "stats":Stats();break;}
 }
 void Heading(string kicker,string title,string? sub=null){Add(surface,T(kicker,11,true,Muted),T(title,32,true,Ink,new Thickness(0,5,0,5)));if(sub!=null)surface.Children.Add(T(sub,13,false,Muted,new Thickness(0,0,0,17)));}
 void Home(){
  Heading("","HUTB期末复习",$"{banks.Count} 科 · {items.Count} 道题");
  var hero=V();Add(hero,T("复习进度",13,true,Brushes.White),T($"{items.Keys.Count(data.Answers.ContainsKey)} / {items.Count}",40,true,Brushes.White),T("",13,false,BrushOf("#D4E7DA")),Bar(items.Count>0?100.0*items.Keys.Count(data.Answers.ContainsKey)/items.Count:0,Brushes.White));surface.Children.Add(Box(hero,Green,new Thickness(23),new CornerRadius(18),Green));
  if(data.Round?.Ids.Count>0)surface.Children.Add(Btn("继续上次练习 ›",Resume));
  surface.Children.Add(T("选择科目",23,true,Ink,new Thickness(0,19,0,9)));
  var grid=new UniformGrid{Columns=2};
  for(int i=0;i<banks.Count;i++){var b=banks[i];int done=b.Questions.Count(q=>data.Answers.ContainsKey(q.Id));var panel=V();Add(panel,T($"0{i+1}",22,true,Green),T(b.Name,23,true,Ink,new Thickness(0,3,0,3)),T($"{b.Questions.Count} 题  ·  已练 {done}",13,false,Muted),Bar(100.0*done/b.Questions.Count));var card=Box(panel,Card,new Thickness(17));card.Margin=new Thickness(0,0,12,12);card.Cursor=Cursors.Hand;card.MouseLeftButtonUp+=(s,e)=>{bank=b;mode="all";chapter="";Go("bank");};grid.Children.Add(card);}surface.Children.Add(grid);
  surface.Children.Add(T("",12,false,Muted));
 }
 List<Q> Pool()=>bank!.Questions.Where(q=>(chapter==""||q.ChapterId==chapter)&&(MatchQuestionType(q,mode)||mode=="unseen"&&!data.Answers.ContainsKey(q.Id)||mode=="source"&&State(q,bank)=="source")).ToList();
 string LimitText="";
 void BankPage(){
  if(bank==null){Go("home");return;}Heading(bank.Questions.Count+" 题",bank.Name,"");
  var panel=V();int done=bank.Questions.Count(q=>data.Answers.ContainsKey(q.Id));Add(panel,T($"已练 {done} / {bank.Questions.Count}",18,true),Bar(100.0*done/bank.Questions.Count));surface.Children.Add(Box(panel));
  surface.Children.Add(T("题型 / 范围",14,true));var chips=H();foreach(var x in TypeFilters().Concat(new[]{("unseen","未刷"),("source","原资料答案")})){var k=x.Item1;chips.Children.Add(Btn(x.Item2,()=>{mode=k;Go("bank");},mode==k));}surface.Children.Add(chips);
  surface.Children.Add(T("章节 / 试卷",14,true));var box=new ComboBox{Height=39,FontSize=15,Margin=new Thickness(0,7,0,18),ItemsSource=new[]{new Chapter{Id="",Title="全部章节"}}.Concat(bank.Chapters).ToList(),DisplayMemberPath="Title",SelectedValuePath="Id",SelectedValue=chapter};box.SelectionChanged+=(s,e)=>{chapter=(string?)box.SelectedValue??"";Go("bank");};surface.Children.Add(box);
  var card=V();Add(card,T($"当前范围：{Pool().Count} 道题",20,true),T("本轮题数（留空刷完）",13,false,Muted,new Thickness(0,8,0,4)));limitBox=new TextBox{Height=39,FontSize=16,Text=LimitText,Padding=new Thickness(9),MaxWidth=270,HorizontalAlignment=HorizontalAlignment.Left};limitBox.TextChanged+=(s,e)=>LimitText=limitBox.Text;card.Children.Add(limitBox);surface.Children.Add(Box(card));var actions=H();Add(actions,Btn("顺序刷题",()=>StartBank(false,false)),Btn("随机刷题",()=>StartBank(true,false),false),Btn("模拟测验",()=>StartBank(true,true),false));surface.Children.Add(actions);surface.Children.Add(T("模拟测验仅含有来源答案的客观题。",13,false,Muted));
 }
 void StartBank(bool random,bool exam){if(bank==null)return;var qs=Pool();if(exam)qs=qs.Where(q=>CanAutoGrade(q,bank)).ToList();if(random)qs=qs.OrderBy(x=>Random.Shared.Next()).ToList();int n=int.TryParse(LimitText,out var x)&&x>0?Math.Min(x,qs.Count):qs.Count;Start(qs.Take(n).Select(q=>q.Id).ToList(),exam?"exam":"practice",exam?"模拟测验":"练习");}
 void Start(List<string> ids,string kind,string title){if(ids.Count==0){MessageBox.Show("当前范围没有可练习题目。");return;}if(!qa&&data.Round?.Ids.Count>0&&MessageBox.Show("开始新一轮将替换未完成练习，已保存的学习记录不会删除。","继续？",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;round=new Round{Ids=ids,Index=0,Title=title,Kind=kind,From=view,BankId=bank?.Id??""};data.Round=round;selected.Clear();typed="";Save();Go("quiz");}
 void Resume(){if(data.Round==null)return;round=data.Round;round.Ids=round.Ids.Where(items.ContainsKey).ToList();if(round.Ids.Count==0){data.Round=null;Save();Go("home");return;}round.Index=Math.Clamp(round.Index,0,round.Ids.Count-1);if(round.BankId!="")bank=banks.FirstOrDefault(b=>b.Id==round.BankId);Restore();Go("quiz");}
 (Bank b,Q q) Current()=>items[round!.Ids[round.Index]];
 void Restore(){var id=round!.Ids[round.Index];var r=round.Results.GetValueOrDefault(id)??round.Drafts.GetValueOrDefault(id);selected=r?.Chosen.ToHashSet()??new();typed=r?.Text??"";}
 void DraftAndSave(){if(round==null)return;if(answerBox!=null)typed=answerBox.Text;round.Drafts[round.Ids[round.Index]]=new Result{Chosen=selected.ToList(),Text=typed};data.Round=round;Save();}
 static readonly Lazy<ZipArchive> ImagePack=new(()=>new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("images.zip")??throw new InvalidDataException("图像资源缺失"),ZipArchiveMode.Read));
 static BitmapImage Decode(string u){
  using var ms=new MemoryStream();
  if(u.StartsWith("hutbimg:",StringComparison.Ordinal)){
   var id=u["hutbimg:".Length..];
   if(!Regex.IsMatch(id,"^[a-f0-9]{64}$"))throw new InvalidDataException("图像引用格式非法");
   var e=ImagePack.Value.GetEntry(id+".png")??throw new InvalidDataException("图像引用无对应资源");
   using var file=e.Open();file.CopyTo(ms);
  }else{var raw=Convert.FromBase64String(u[(u.IndexOf(',')+1)..]);ms.Write(raw);}
  ms.Position=0;var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=ms;img.EndInit();img.Freeze();return img;
 }
 static int VerifyPackedImages(){
  if(ImagePack.Value.Entries.Count!=PublicSourcePolicy.ExpectedImages)throw new InvalidDataException("图像资产数量不一致");
  foreach(var e in ImagePack.Value.Entries){
   if(!Regex.IsMatch(e.FullName,@"^[a-f0-9]{64}\.png$"))throw new InvalidDataException("非法图像资源名");
   using var fs=e.Open();var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(fs)).ToLowerInvariant();
   if(digest+".png"!=e.FullName)throw new InvalidDataException("图像资产校验失败");
  }
  return ImagePack.Value.Entries.Count;
 }
 void RenderImage(Panel p,string uri){if(!ValidImage.IsMatch(uri))return;try{var bmp=Decode(uri);var image=new Image{Source=bmp,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,MaxHeight=420,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,7,0,7),Cursor=Cursors.Hand};image.MouseLeftButtonUp+=(s,e)=>{var w=new Window{Title="原题图片",Owner=this,Width=900,Height=650,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Card};w.Content=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new Image{Source=bmp,Stretch=Stretch.None}};w.ShowDialog();};p.Children.Add(image);}catch{p.Children.Add(T("（原题图片无法解码，原始数据保留）",12,false,Red));}}
 void Rich(Panel p,string s,double size=15,bool bold=false,Brush? color=null){int at=0;foreach(Match m in InlineImage.Matches(s??"")){if(m.Index>at)p.Children.Add(T(s[at..m.Index],size,bold,color));RenderImage(p,m.Groups[1].Value);at=m.Index+m.Length;}if(at<(s??"").Length)p.Children.Add(T(s[at..],size,bold,color));}
 void Quiz(){
  if(round==null){Go("home");return;}var (b,q)=Current();var result=round.Results.GetValueOrDefault(q.Id);bool exam=round.Kind=="exam",show=result!=null&&!exam;
  var top=H();Add(top,Btn("‹ 返回",Exit,false),Btn(data.Fav.Contains(q.Id)?"★ 已收藏":"☆ 收藏",()=>{if(!data.Fav.Add(q.Id))data.Fav.Remove(q.Id);Save();RefreshQuiz();},false));surface.Children.Add(top);
  Add(surface,T($"{b.Name}  ·  {round.Title}",13,true,Muted),T($"{round.Index+1} / {round.Ids.Count}",27,true),Bar(100.0*(round.Index+1)/round.Ids.Count));
  var meta=H();Add(meta,T(Type(q),13,true,Green,new Thickness(0,0,15,0)),T(Tag(q,b),13,true,State(q,b)=="source"?Green:Amber));surface.Children.Add(meta);
  var qpanel=V();Rich(qpanel,q.Question,22,true);if(q.RequiresReview==true||q.ImageReviewStatus=="requiresReview")qpanel.Children.Add(T(q.ImageReviewNote!=""?q.ImageReviewNote:"本题答案或题面建议手动复查。",13,true,Amber));var embedded=InlineImage.Matches(q.Question).Select(m=>m.Groups[1].Value).ToHashSet();foreach(var image in q.Images)if(embedded.Add(image.DataUrl))RenderImage(qpanel,image.DataUrl);surface.Children.Add(Box(qpanel,Card,new Thickness(20)));
  var opts=q.Options;if(q.Type=="judge"&&opts.Count==0)opts=new List<Option>{new(){Key="A",Text="正确"},new(){Key="B",Text="错误"}};
  if(opts.Count>0){foreach(var o in opts){var isSel=selected.Contains(o.Key);var panel=new DockPanel{LastChildFill=true};var num=T(o.Key,16,true,Green,new Thickness(0,0,14,0));num.Width=32;DockPanel.SetDock(num,Dock.Left);panel.Children.Add(num);var v=V();Rich(v,o.Text,17);panel.Children.Add(v);var opt=Box(panel,show&&q.Answer.Contains(o.Key)?Soft:show&&isSel&&State(q,b)!="missing"?BrushOf("#F5E2DB"):isSel?Soft:Card,new Thickness(15),new CornerRadius(12),isSel?Green:Line);opt.Cursor=Cursors.Hand;opt.MouseLeftButtonUp+=(s,e)=>{if(!show)Select(o.Key);};surface.Children.Add(opt);}}
  else {surface.Children.Add(T("你的答案",13,false,Muted));answerBox=new TextBox{Text=typed,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=100,FontSize=16,Padding=new Thickness(10),IsReadOnly=show,Margin=new Thickness(0,6,0,14)};answerBox.TextChanged+=(s,e)=>typed=answerBox.Text;surface.Children.Add(answerBox);}
  if(show){var resultPanel=V();string title=State(q,b)=="missing"?"暂无可靠答案":result!.Correct==null?"对照参考，自评掌握":result.Correct==true?"回答正确":"需要再复习";resultPanel.Children.Add(T(title,20,true,result.Correct==false?Red:Green,new Thickness(0,0,0,10)));Rich(resultPanel,q.Answer.Count>0?string.Join("；",q.Answer):"原资料未提供",18,true);if(q.AnswerText.Count>0&&!q.AnswerText.SequenceEqual(q.Answer))Rich(resultPanel,string.Join("；",q.AnswerText),16);if(q.Analysis!=""){resultPanel.Children.Add(T("解析",13,true,Muted,new Thickness(0,12,0,6)));Rich(resultPanel,q.Analysis,15);}if(result.Correct==null&&State(q,b)!="missing"){var row=H();Add(row,Btn("掌握了",()=>SelfGrade(true),false),Btn("还不会",()=>SelfGrade(false),false,BrushOf("#F5E2DB"),Red));resultPanel.Children.Add(row);}surface.Children.Add(Box(resultPanel,result.Correct==false?BrushOf("#F5E2DB"):Soft));surface.Children.Add(T("题目出处："+q.Source,12,false,Muted));}
  var bar=H();var prev=Btn("← 上一题",()=>Advance(-1),false);prev.IsEnabled=round.Index>0;bar.Children.Add(prev);
  if(exam)bar.Children.Add(Btn(round.Index==round.Ids.Count-1?"交卷":"保存并下一题 →",Submit));else if(show)bar.Children.Add(Btn(round.Index==round.Ids.Count-1?"完成本轮":"下一题 →",()=>Advance(1)));else bar.Children.Add(Btn(opts.Count>0&&State(q,b)!="missing"?"确认答案  ↵":"查看答案  ↵",Submit));
  surface.Children.Add(bar);surface.Children.Add(T("快捷键：A–H 选项 · Enter 确认/下一题 · ←/→ 切题 · Ctrl+F 收藏",12,false,Muted));
 }
 void RefreshQuiz(){var offset=scroller.VerticalOffset;Go("quiz");Dispatcher.BeginInvoke(new Action(()=>scroller.ScrollToVerticalOffset(offset)));}
 void Select(string key){if(round==null)return;var q=Current().q;if(!q.Options.Any(o=>o.Key==key)&&!(q.Type=="judge"&&q.Options.Count==0&&key is "A" or "B"))return;if(round.Kind!="exam"&&round.Results.ContainsKey(q.Id))return;if(q.Type=="multiple"){if(!selected.Add(key))selected.Remove(key);}else{selected.Clear();selected.Add(key);}if(round.Kind=="exam")round.Results.Remove(q.Id);RefreshQuiz();}
 void Record(string id,bool? correct){if(correct==null)return;var a=data.Answers.GetValueOrDefault(id)??new();a.N++;if(correct==true)a.Right++;a.Last=correct.Value;data.Answers[id]=a;}
 void Submit(){if(round==null)return;var (b,q)=Current();if(round.Kind!="exam"&&round.Results.ContainsKey(q.Id)){Advance(1);return;}if(q.Options.Count>0&&selected.Count==0&&State(q,b)!="missing"&&round.Kind!="exam"){MessageBox.Show("请先选择答案。");return;}if(answerBox!=null)typed=answerBox.Text;bool? ok=!CanAutoGrade(q,b)?null:Same(selected,q.Answer);round.Results[q.Id]=new Result{Chosen=selected.ToList(),Text=typed,Correct=ok};if(round.Kind!="exam")Record(q.Id,ok);Save();if(round.Kind=="exam")Advance(1);else RefreshQuiz();}
 void SelfGrade(bool ok){if(round==null)return;var id=Current().q.Id;if(round.Results[id].Correct!=null)return;round.Results[id].Correct=ok;Record(id,ok);Save();RefreshQuiz();}
 void Advance(int delta){if(round==null)return;if(round.Index+delta<0)return;if(round.Index+delta>=round.Ids.Count){Finish();return;}DraftAndSave();round.Index+=delta;Restore();Save();Go("quiz");}
 void Finish(){if(round==null)return;var r=round;int total=r.Results.Count,scored=r.Results.Values.Count(x=>x.Correct!=null),correct=r.Results.Values.Count(x=>x.Correct==true);if(r.Kind=="exam")foreach(var x in r.Results)Record(x.Key,x.Value.Correct);round=null;data.Round=null;Save();view="done";Go("done");Heading("","本轮完成",$"已查看 / 作答 {total} 道题");var p=V();Add(p,T($"{correct} / {scored}",40,true,Green),T("正确题 / 可评题（待核、自评未完成不计分）",13,false,Muted));surface.Children.Add(Box(p));surface.Children.Add(Btn("返回题库",()=>Go("home")));}
 void Exit(){if(round==null){Go("home");return;}DraftAndSave();if(round.From=="bank"&&bank!=null)Go("bank");else if(round.From=="paper")Go("home");else Go(round.From is "wrong" or "fav"?round.From:"home");}
 List<(Bank b,Q q)> ReviewList()=>items.Values.Where(x=>(view=="wrong"?data.Answers.TryGetValue(x.q.Id,out var a)&&!a.Last:data.Fav.Contains(x.q.Id))&&(listFilter==""||x.b.Name==listFilter)&&MatchQuestionType(x.q,reviewMode)).ToList();
 void ListPage(){Heading("",view=="wrong"?"错题本":"收藏夹","");var combo=new ComboBox{ItemsSource=new[]{""}.Concat(banks.Select(b=>b.Name)).ToList(),SelectedItem=listFilter,Height=38,Margin=new Thickness(0,0,0,15)};combo.SelectionChanged+=(s,e)=>{listFilter=combo.SelectedItem?.ToString()??"";listPage=0;Go(view);};surface.Children.Add(combo);var filters=H();foreach(var pair in TypeFilters()){var key=pair.Item1;filters.Children.Add(Btn(pair.Item2,()=>{reviewMode=key;listPage=0;Go(view);},reviewMode==key));}surface.Children.Add(filters);var list=ReviewList();if(list.Count==0){surface.Children.Add(Box(T(view=="wrong"?"暂无错题":"暂无收藏",16,false,Muted)));return;}surface.Children.Add(Btn($"开始复习 {list.Count} 道",()=>Start(list.Select(x=>x.q.Id).ToList(),"practice",view=="wrong"?"错题复习":"收藏复习")));if(listPage*25>=list.Count)listPage=0;foreach(var x in list.Skip(listPage*25).Take(25)){var panel=V();Add(panel,T(x.b.Name+" · "+Type(x.q),12,false,Muted),T(InlineImage.Replace(x.q.Question,"[图片]").Length>135?InlineImage.Replace(x.q.Question,"[图片]")[..135]+"…":InlineImage.Replace(x.q.Question,"[图片]"),16,true));var card=Box(panel);card.Cursor=Cursors.Hand;card.MouseLeftButtonUp+=(s,e)=>Start(new(){x.q.Id},"practice","单题复习");surface.Children.Add(card);}var row=H();Add(row,Btn("上一页",()=>{if(listPage>0)listPage--;Go(view);},false),T($"{listPage+1} / {(list.Count+24)/25}",14,true),Btn("下一页",()=>{if((listPage+1)*25<list.Count)listPage++;Go(view);},false));surface.Children.Add(row);}
 void Stats(){Heading("","学习进度","进度仅保存在本机");var active=data.Answers.Where(x=>items.ContainsKey(x.Key)).Select(x=>x.Value).ToList();int n=active.Sum(a=>a.N),right=active.Sum(a=>a.Right);var grid=new UniformGrid{Columns=2};foreach(var x in new[]{("已练题目",active.Count.ToString()),("累计作答",n.ToString()),("累计正确率",n>0?$"{100.0*right/n:F0}%":"0%"),("待复习错题",active.Count(a=>!a.Last).ToString())}){var p=V();Add(p,T(x.Item1,14,false,Muted),T(x.Item2,32,true,Green));var card=Box(p);card.Margin=new Thickness(0,0,12,12);grid.Children.Add(card);}surface.Children.Add(grid);foreach(var b in banks){int q=b.Questions.Count(x=>data.Answers.ContainsKey(x.Id));var p=V();Add(p,T($"{b.Name}  ·  {q}/{b.Questions.Count}",17,true),Bar(100.0*q/b.Questions.Count));surface.Children.Add(Box(p));}}
 void HandleKey(object sender,KeyEventArgs e){if(view!="quiz"||round==null||Keyboard.FocusedElement is TextBox)return;if(e.Key>=Key.A&&e.Key<=Key.H){if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){ToggleStar();}else Select(e.Key.ToString());e.Handled=true;}else if(e.Key==Key.Enter){Submit();e.Handled=true;}else if(e.Key==Key.Left){Advance(-1);e.Handled=true;}else if(e.Key==Key.Right){if(round.Results.ContainsKey(Current().q.Id))Advance(1);e.Handled=true;}else if(e.Key==Key.Escape){Exit();e.Handled=true;}}
 void ToggleStar(){var id=Current().q.Id;if(!data.Fav.Add(id))data.Fav.Remove(id);Save();RefreshQuiz();}
 void Shot(string name){UpdateLayout();var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(this);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var file=File.Create(Path.Combine(AppContext.BaseDirectory,name));enc.Save(file);}
 void RunQA(){
  try{
   data=new Progress();round=null;Go("home");Shot("qa-home.png");
   int linked=0;
   foreach(var p in papers){
    var ids=PaperQuestionIds(p);linked+=ids.Count;
    if(ids.Count(id=>MatchQuestionType(items[id].q,"objective"))+ids.Count(id=>MatchQuestionType(items[id].q,"subjective"))!=ids.Count)throw new Exception("paper category split failed");
   }
   if(papers.Count!=PublicSourcePolicy.ExpectedPapers||linked!=items.Count||banks.Any(b=>b.Questions.Count==0))throw new Exception("local provenance coverage mismatch");
   // Exercise the real course view after changing both category and chapter.
   foreach(var b in banks){bank=b;chapter="";mode="objective";var objective=Pool();mode="subjective";var subjective=Pool();if(objective.Count+subjective.Count!=b.Questions.Count||objective.Any(q=>!IsObjective(q))||subjective.Any(IsObjective))throw new Exception("objective/subjective partition failure");foreach(var ch in b.Chapters){chapter=ch.Id;mode="objective";var o=Pool();mode="subjective";var sub=Pool();if(o.Count+sub.Count!=b.Questions.Count(q=>q.ChapterId==ch.Id)||o.Concat(sub).Any(q=>q.ChapterId!=ch.Id))throw new Exception("category/chapter intersection failed");}}
   bank=banks.First(b=>b.Questions.Count>0);chapter=bank.Chapters.FirstOrDefault()?.Id??"";mode="objective";Go("bank");Shot("qa-filter-objective.png");mode="subjective";Go("bank");Shot("qa-filter-subjective.png");chapter="";mode="all";
   int packedImages=VerifyPackedImages();int gradeCount=items.Values.Count(x=>CanAutoGrade(x.q,x.b));if(banks.Count!=PublicSourcePolicy.ExpectedBanks||items.Count!=PublicSourcePolicy.ExpectedQuestions||gradeCount!=PublicSourcePolicy.ExpectedAutoGrade)throw new Exception($"public data count mismatch; grade={gradeCount}");
   string result="no source-answer objective items";
   var valid=items.Values.FirstOrDefault(x=>CanAutoGrade(x.q,x.b)&&x.q.Options.Any(o=>x.q.Answer.Contains(o.Key)));
   if(valid.q!=null){
    bank=valid.b;mode="all";chapter="";Go("bank");
    Start(new(){valid.q.Id},"practice","练习");
    Shot("qa-quiz.png");foreach(var key in valid.q.Answer)Select(key);Submit();Shot("qa-source-answer.png");ToggleStar();
    if(data.Answers.Count!=1||data.Fav.Count!=1)throw new Exception("record test failed");
    var saved=JsonSerializer.Deserialize<Progress>(File.ReadAllText(path),App.Json);if(saved==null||!saved.Answers.ContainsKey(valid.q.Id)||!saved.Fav.Contains(valid.q.Id))throw new Exception("progress persistence failed");result="review, answer, favorites and persisted progress PASS";view="fav";reviewMode=IsObjective(valid.q)?"objective":"subjective";if(!ReviewList().Any(x=>x.q.Id==valid.q.Id))throw new Exception("favorites type filter failed");reviewMode=IsObjective(valid.q)?"subjective":"objective";if(ReviewList().Any(x=>x.q.Id==valid.q.Id))throw new Exception("favorites opposite type filter failed");reviewMode="all";
   }
   var missing=items.Values.FirstOrDefault(x=>State(x.q,x.b)=="missing");
   if(missing.q!=null){var before=data.Answers.Count;round=null;data.Round=null;Start(new(){missing.q.Id},"practice","待核答案验证");if(missing.q.Options.Count>0)Select(missing.q.Options.First().Key);Submit();if(round!.Results[missing.q.Id].Correct!=null||data.Answers.Count!=before)throw new Exception("missing answer was auto-graded");Shot("qa-missing-answer.png");result+="; missing answer not auto-graded";}
   var reference=items.Values.FirstOrDefault(x=>x.b.Name=="统计学"&&State(x.q,x.b)=="ref"&&Tag(x.q,x.b).Contains("AI参考")&&x.q.Type=="single"&&x.q.Question.Length<90&&x.q.Analysis.Length<160&&x.q.Options.Any(o=>x.q.Answer.Contains(o.Key)));
   if(reference.q==null)reference=items.Values.FirstOrDefault(x=>State(x.q,x.b)=="ref"&&Tag(x.q,x.b).Contains("AI参考"));
   if(reference.q!=null){var before=data.Answers.Count;round=null;data.Round=null;Start(new(){reference.q.Id},"practice","参考答案验证");if(reference.q.Options.Count>0)Select(reference.q.Options.FirstOrDefault(o=>reference.q.Answer.Contains(o.Key))?.Key??reference.q.Options.First().Key);Submit();if(round!.Results[reference.q.Id].Correct!=null||data.Answers.Count!=before)throw new Exception("reference answer was auto-graded");Shot("qa-reference-answer.png");SelfGrade(true);if(data.Answers.Count!=before+1||data.Answers[reference.q.Id].Last!=true)throw new Exception("manual AI reference self-evaluation did not persist");result+="; AI reference answer not auto-graded, manual self-evaluation PASS";}
   string imageSummary="no inline images available";
   var img=items.Values.FirstOrDefault(x=>InlineImage.IsMatch(x.q.Question)||x.q.Images.Any());
   if(img.q!=null){
    round=null;data.Round=null;Start(new(){img.q.Id},"practice","图像验证");Shot("qa-image.png");
    var found=InlineImage.Match(img.q.Question);var bitmap=Decode(found.Success?found.Groups[1].Value:img.q.Images[0].DataUrl);
    if(bitmap.PixelHeight<1)throw new Exception("decode failed");imageSummary=$"{bitmap.PixelWidth}x{bitmap.PixelHeight}";
   }
   File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"qa-result.txt"),$"PASS native WPF; banks={banks.Count}; questions={items.Count}; papers={papers.Count}; linked={linked}; local paper provenance verified; automatic grade allowed={gradeCount}; unique approved image assets={packedImages}; objective/subjective course/chapter/favorites filters PASS; {result}; image={imageSummary}",Encoding.UTF8);
  }catch(Exception e){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"qa-result.txt"),e.ToString());}
  finally{Close();}
 }
}