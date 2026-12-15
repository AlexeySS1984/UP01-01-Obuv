using System;
using System.Data;
using System.Windows.Documents;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Obuv;

public partial class Shop : Window
{
    static readonly string Root = AppContext.BaseDirectory;
    static readonly Brush Accent = Brushes.MediumSpringGreen;
    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(22,43,37));
    readonly TextBox login = new();
    readonly PasswordBox password = new();
    readonly TextBlock notice = Label("");
    Panel activeBar;
    DockPanel activePage;
    readonly StackPanel rows = new();
    readonly TextBox search = new(){Width=210};
    readonly ComboBox supplier = new(){Width=180};
    readonly ComboBox sort = new(){Width=195};
    readonly TextBlock count = Label("");
    readonly ScrollViewer scroll = new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    string role = "";
    string person = "";
    bool staff => role is "Менеджер" or "Администратор";

    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        var shop = new Shop();
        if (args.Length==2 && args[0]=="--check")
            shop.Loaded += async (_,_) => await shop.Check(args[1]);
        app.Run(shop);
    }

    Shop()
    {
        FontFamily = new FontFamily("Times New Roman");
        FontSize = 18;
        Foreground = Ink;
        Background = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = Picture("Icon.ico",40).Source;
        scroll.Content = rows;
        search.TextChanged += (_,_) => Refresh();
        supplier.SelectionChanged += (_,_) => Refresh();
        sort.SelectionChanged += (_,_) => Refresh();
        password.KeyDown += (_,e) => {
            if (e.Key==System.Windows.Input.Key.Enter) SignIn();
        };
        Start();
    }

    static TextBlock Label(string value,double size=17,bool bold=false) => new(){
        Text=value,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,Margin=new Thickness(3),VerticalAlignment=VerticalAlignment.Center};

    static Image Picture(string file,int width)
    {
        foreach (var name in new[]{file,"picture.png"})
        {
            try
            {
                var path = Path.Combine(Root,"Images",Path.GetFileName(name));
                if (!File.Exists(path)) continue;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path);
                bitmap.EndInit();
                return new Image{Source=bitmap,Width=width,Height=width,Stretch=Stretch.Uniform};
            }
            catch (Exception) { continue; }
        }
        return new Image{Width=width};
    }

    static Button ActionButton(string caption,Action action,bool primary=false)
    {
        var button = new Button{Content=caption,Background=primary?Accent:Brushes.White,
            Padding=new Thickness(14,7,14,7),Margin=new Thickness(4),BorderBrush=Ink,
            Foreground=Ink,VerticalAlignment=VerticalAlignment.Center};
        button.Click += (_,_) => action();
        return button;
    }

    static DataTable Query(string sql,string user="")
    {
        var options = new SqliteConnectionStringBuilder{DataSource=Path.Combine(Root,"Obuv.db"),
            Mode=SqliteOpenMode.ReadOnly,ForeignKeys=true,DefaultTimeout=3};
        using var connection = new SqliteConnection(options.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (sql.Contains("@login")) command.Parameters.AddWithValue("@login",user);
        using var reader = command.ExecuteReader();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    void Start()
    {
        Detach();
        role = "";
        person = "";
        login.Clear();
        password.Clear();
        notice.Text = "";
        Title = "ООО «Обувь»  •  Вход в систему";
        MinWidth = 430;
        MinHeight = 570;
        Width = 510;
        Height = 620;
        var panel = new StackPanel{Width=345,VerticalAlignment=VerticalAlignment.Center};
        Content = null;
        panel.Children.Add(Picture("Icon.png",105));
        panel.Children.Add(Label("ООО «Обувь»",30,true));
        panel.Children.Add(Label("Вход в систему",21));
        panel.Children.Add(Label("Логин"));
        login.Padding = password.Padding = new Thickness(7);
        panel.Children.Add(login);
        panel.Children.Add(Label("Пароль"));
        panel.Children.Add(password);
        notice.Foreground = Brushes.DarkRed;
        notice.MinHeight = 28;
        panel.Children.Add(notice);
        panel.Children.Add(ActionButton("Войти",SignIn,true));
        panel.Children.Add(ActionButton("Войти как гость",()=>Open("Гость","Гость")));
        activeBar = panel;
        Content = new Border{BorderBrush=Brushes.Chartreuse,BorderThickness=new Thickness(0,9,0,0),Child=panel};
        Center();
    }

    void Center()
    {
        Left = Math.Max(0,(SystemParameters.WorkArea.Width-Width)/2);
        Top = Math.Max(0,(SystemParameters.WorkArea.Height-Height)/2);
    }

    void SignIn()
    {
        try
        {
            var users = Query("SELECT u.*,r.Name Role FROM Users u JOIN Roles r ON r.Id=u.RoleId WHERE Login=@login",login.Text.Trim());
            if (users.Rows.Count==1)
            {
                var user = users.Rows[0];
                var hash = Rfc2898DeriveBytes.Pbkdf2(password.Password,(byte[])user["Salt"],150000,HashAlgorithmName.SHA256,32);
                if (CryptographicOperations.FixedTimeEquals(hash,(byte[])user["PasswordHash"]))
                {
                    Open(user["Role"].ToString(),user["FullName"].ToString());
                    return;
                }
            }
            notice.Text = "Неверный логин или пароль. Повторите ввод.";
        }
        catch (Exception) { notice.Text = "Не удалось открыть базу Obuv.db."; }
    }

    void Open(string access,string name)
    {
        password.Clear();
        search.Clear();
        supplier.Items.Clear();
        sort.Items.Clear();
        sort.Items.Add("По умолчанию");
        sort.Items.Add("Сначала дешевле");
        sort.Items.Add("Сначала дороже");
        sort.Items.Add("Остаток ↑");
        sort.Items.Add("Сначала со скидкой");
        sort.Items.Add("Остаток ↓");
        sort.SelectedIndex = 0;
        supplier.Items.Add("Все поставщики");
        supplier.SelectedIndex = 0;
        if (access is "Менеджер" or "Администратор")
        {
            try
            {
                foreach (DataRow item in Query("SELECT Name FROM Suppliers ORDER BY Name").Rows)
                    supplier.Items.Add(item[0]);
            }
            catch (Exception) { notice.Text = "Проверьте файл Obuv.db."; return; }
        }
        role = access;
        person = name;
        MinWidth = 900;
        MinHeight = 500;
        Width = Math.Min(1120,SystemParameters.WorkArea.Width);
        Height = Math.Min(790,SystemParameters.WorkArea.Height);
        Center();
        ShowPage(false);
    }

    void Detach()
    {
        activeBar?.Children.Clear();
        activePage?.Children.Remove(scroll);
    }

    void ShowPage(bool orders)
    {
        if (orders && !staff) return;
        Detach();
        string heading = orders?"Заказы":"Каталог обуви";
        Title = "ООО «Обувь»  •  "+heading;
        var page = new DockPanel{Background=Brushes.White};
        var header = new DockPanel{Background=Brushes.Chartreuse,LastChildFill=false};
        header.Children.Add(Picture("Icon.png",65));
        header.Children.Add(Label(heading,27,true));
        void Right(UIElement element)
        {
            DockPanel.SetDock(element,Dock.Right);
            header.Children.Add(element);
        }
        var account = new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,16,0)};
        account.Children.Add(Label(person,18,true));
        if (role!="Гость") account.Children.Add(Label(role.StartsWith("Автор")?"Клиент":role,15));
        Right(account);
        Right(ActionButton("Выйти",Start));
        if (staff) Right(ActionButton(orders?"Назад":"Заказы",()=>ShowPage(!orders),true));
        DockPanel.SetDock(header,Dock.Top);
        page.Children.Add(header);
        var bar = new WrapPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(12,8,12,8)};
        DockPanel.SetDock(bar,Dock.Top);
        page.Children.Add(bar);
        if (staff && !orders)
        {
            bar.Children.Add(Label("Поиск"));
            bar.Children.Add(search);
            bar.Children.Add(supplier);
            bar.Children.Add(sort);
        }
        if (Admin)
            bar.Children.Add(ActionButton(orders?"Добавить заказ":"Добавить товар",()=>Edit(orders,null),true));
        bar.Children.Add(count);
        page.Children.Add(scroll);
        Content = page;
        Refresh(orders);
        activePage = page;
        activeBar = bar;
    }

    void Refresh(bool orders=false)
    {
        if (role=="") return;
        rows.Children.Clear();
        scroll.ScrollToTop();
        count.Text = "";
        try
        {
            if (orders && staff)
            {
                var result = Query(@"SELECT o.*,u.FullName,p.Address,s.Name Status,
                    (SELECT group_concat(Article || ' × ' || Quantity, '   /   ') FROM OrderItems WHERE OrderId=o.Id) Items
                    FROM Orders o JOIN Users u ON u.Id=o.UserId JOIN PickupPoints p ON p.Id=o.PointId
                    JOIN Statuses s ON s.Id=o.StatusId ORDER BY o.Id");
                foreach (DataRow r in result.Rows)
                {
                    var card = new DockPanel();
                    string date = r.IsNull("OrderedOn")?"требует уточнения":DateTime.Parse(r["OrderedOn"].ToString()).ToString("dd.MM.yyyy");
                    var right = new StackPanel{VerticalAlignment=VerticalAlignment.Center,Width=166};
                    right.Children.Add(Label("Дата выдачи"));
                    right.Children.Add(Label(DateTime.Parse(r["DeliveryOn"].ToString()).ToString("dd.MM.yyyy"),22,true));
                    var box = new Border{Child=right,Padding=new Thickness(12,0,0,0),BorderBrush=Ink,BorderThickness=new Thickness(1,0,0,0)};
                    DockPanel.SetDock(box,Dock.Right);
                    card.Children.Add(box);
                    var details = new StackPanel();
                    if (Admin)
                        details.Children.Add(Label($"Заказ № {r["Id"]}    /    {r["Items"]}",21,true));
                    else
                        details.Children.Add(Label(r["Items"].ToString(),21,true));
                    details.Children.Add(Label($"Статус   {r["Status"]}       •       {r["FullName"]}       •       Код   {r["PickupCode"]}"));
                    details.Children.Add(Label($"Пункт выдачи   {r["Address"]}"));
                    details.Children.Add(Label($"Дата заказа   {date}"));
                    card.Children.Add(details);
                    Frame(card,r,true,Brushes.White);
                }
                count.Text = $"Заказов   {rows.Children.Count}";
                return;
            }
            var data = Query("SELECT * FROM Catalog ORDER BY Article");
            var list = data.AsEnumerable().Where(r=>!staff ||
                ((supplier.SelectedIndex<=0 || Equals(r["Supplier"],supplier.SelectedItem)) &&
                search.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).All(term =>
                    string.Join(" ",r.ItemArray).Contains(term,StringComparison.CurrentCultureIgnoreCase))));
            decimal Price(DataRow r) => (long)r["PriceKopecks"]*(100-(long)r["Discount"])/10000m;
            if (staff) list = sort.SelectedIndex switch {
                1=>list.OrderBy(Price),2=>list.OrderByDescending(Price),
                3=>list.OrderBy(r=>r["Total"]),4=>list.OrderByDescending(r=>r["Discount"]),5=>list.OrderByDescending(r=>r["Total"]),_=>list};
            foreach (var r in list)
            {
                var card = new DockPanel();
                var discount = (long)r["Discount"];
                var available = (long)r["Total"];
                card.Children.Add(Picture(r["Photo"].ToString(),126));
                var side = new StackPanel{Width=168,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                DockPanel.SetDock(side,Dock.Right);
                side.Children.Add(Label($"Скидка  {discount} %",20,true));
                side.Children.Add(Label(available==0?"Нет в наличии":$"Остаток  {available} {r["Unit"]}",18,true));
                card.Children.Add(side);
                var info = new StackPanel{Margin=new Thickness(18,0,8,0)};
                info.Children.Add(Label($"{r["Category"]}   /   {r["Name"]}     ·     {r["Article"]}",21,true));
                info.Children.Add(Label(r["Description"].ToString()));
                info.Children.Add(Label($"Производитель  {r["Manufacturer"]}      Поставщик  {r["Supplier"]}"));
                info.Children.Add(Label($"Размер и остаток ({r["Unit"]})    {r["Sizes"]}"));
                var prices = new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.White,HorizontalAlignment=HorizontalAlignment.Left};
                if (discount>0)
                {
                    var old = Label($"{(long)r["PriceKopecks"]/100m:N2} ₽",18);
                    old.TextDecorations = TextDecorations.Strikethrough;
                    old.Foreground = Brushes.Red;
                    prices.Children.Add(old);
                }
                var final = Label($"{Price(r):N2} ₽",19,true);
                final.Foreground = Brushes.Black;
                prices.Children.Add(final);
                info.Children.Add(prices);
                card.Children.Add(info);
                Frame(card,r,false,available==0?Brushes.LightBlue:discount>15?Brushes.SeaGreen:Brushes.White);
            }
            count.Text = $"Показано   {rows.Children.Count} из {data.Rows.Count}";
            if (rows.Children.Count==0) rows.Children.Add(Label("Товары не найдены. Измените условия поиска."));
        }
        catch (Exception e)
        {
            rows.Children.Clear();
            rows.Children.Add(Label("Не удалось загрузить данные. Проверьте файл Obuv.db и повторите вход."));
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    void Frame(Panel card,DataRow row,bool order,Brush background)
    {
        if (background==Brushes.SeaGreen) TextElement.SetForeground(card,Brushes.White);
        if (Admin)
        {
            card.Background = background;
            card.Cursor = System.Windows.Input.Cursors.Hand;
            card.ToolTip = "Открыть для редактирования или удаления";
            card.MouseLeftButtonUp += (_,_) => Edit(order,row);
        }
        rows.Children.Add(new Border{Child=card,Background=background,BorderBrush=Brushes.LightGray,
            BorderThickness=new Thickness(1),Margin=new Thickness(14,3,14,5),Padding=new Thickness(12,8,12,8)});
    }
}


