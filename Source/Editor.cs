using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace Obuv;

public partial class Shop
{
    bool Admin => role=="Администратор";

    void Edit(bool order,DataRow row)
    {
        if (!Admin) return;
        try
        {
            var form = new Editor(this,order,row);
            if (form.ShowDialog()==true) Refresh(order);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,"Проверьте доступ к базе и повторите открытие. "+ex.Message,
                "Ошибка открытия формы",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }

    sealed partial class Editor : Window
    {
        readonly Shop shop;
        readonly DataRow original;
        readonly bool order;
        readonly StackPanel fields = new(){Margin=new Thickness(16,8,16,8)};
        readonly StackPanel lines = new();
        readonly StackPanel actions = new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        readonly TextBox article=new(), productName=new(), description=new(), price=new(), discount=new(), code=new();
        readonly ComboBox category=new(), maker=new(), supplierBox=new(), unit=new(), point=new(), user=new(), status=new();
        readonly DatePicker created=new(), delivery=new();
        readonly Image preview=new(){Width=150,Height=96,Stretch=Stretch.Uniform};
        BitmapSource replacement;
        string OldPhoto => original?["Photo"].ToString() ?? "";
        string Value(string key,string fallback="") => original==null ? fallback : original[key].ToString();

        public Editor(Shop parent,bool isOrder,DataRow row)
        {
            shop=parent;
            if (!shop.Admin) throw new UnauthorizedAccessException();
            original=row;
            order=isOrder;
            Owner=parent;
            Icon=parent.Icon;
            FontFamily=parent.FontFamily;
            FontSize=17;
            Background=Brushes.White;
            Foreground=Ink;
            Width=730;
            Height=Math.Min(SystemParameters.WorkArea.Height,order?660:810);
            MinWidth=620;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Title=(row==null?"Добавление ":"Редактирование ")+(order?"заказа":"товара");
            var root=new DockPanel{Background=Brushes.White};
            var banner=new Border{Background=Brushes.Chartreuse,Padding=new Thickness(14,8,14,8),Child=Label(Title,23,true)};
            DockPanel.SetDock(banner,Dock.Top);
            root.Children.Add(banner);
            DockPanel.SetDock(actions,Dock.Bottom);
            root.Children.Add(actions);
            root.Children.Add(new ScrollViewer{Content=fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            Content=root;
            if (order) OrderFields();
            else ProductFields();
            actions.Children.Add(ActionButton("Назад",Close));
            if (row!=null) actions.Children.Add(ActionButton(order?"Удалить заказ":"Удалить товар",()=>Submit(true)));
            actions.Children.Add(ActionButton("Сохранить",()=>Submit(false),true));
            actions.Margin=new Thickness(8);
        }

        void Field(string title,FrameworkElement element)
        {
            var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
            var caption=Label(title);
            caption.Width=172;
            row.Children.Add(caption);
            if (element is Control control)
            {
                control.Padding=new Thickness(5,3,5,3);
                control.MinHeight=29;
            }
            row.Children.Add(element);
            fields.Children.Add(row);
        }

        void Options(string title,ComboBox box,string sql,string key)
        {
            box.DisplayMemberPath="Caption";
            box.SelectedValuePath="Id";
            box.ItemsSource=Query(sql).DefaultView;
            if (original!=null) box.SelectedValue=original[key];
            else box.SelectedIndex=0;
            Field(title,box);
        }

        void ProductFields()
        {
            if (original!=null) Field("ID товара",new TextBox{Text=Value("Id"),IsReadOnly=true});
            article.Text=Value("Article");
            article.IsReadOnly=original!=null;
            Field("Артикул",article);
            var photoBar=new StackPanel{Orientation=Orientation.Horizontal};
            preview.Source=Picture(OldPhoto,150).Source;
            photoBar.Children.Add(preview);
            photoBar.Children.Add(ActionButton("Выбрать фото…",ChooseImage));
            photoBar.Children.Add(Label("до 300 × 200",15));
            Field("Фотография",photoBar);
            productName.Text=Value("Name");
            Field("Наименование",productName);
            Options("Категория",category,"SELECT Id,Name Caption FROM Categories","CategoryId");
            description.Text=Value("Description");
            description.TextWrapping=TextWrapping.Wrap;
            description.MinHeight=46;
            Field("Описание",description);
            Options("Производитель",maker,"SELECT Id,Name Caption FROM Manufacturers","ManufacturerId");
            Options("Поставщик",supplierBox,"SELECT Id,Name Caption FROM Suppliers","SupplierId");
            Options("Единица измерения",unit,"SELECT Id,Name Caption FROM Units","UnitId");
            price.Text=original==null?"":((long)original["PriceKopecks"]/100m).ToString("F2");
            discount.Text=Value("Discount","0");
            Field("Цена, ₽",price);
            Field("Скидка, %",discount);
            AddLines("Остатки по размерам","Добавить размер");
            if (original!=null)
                foreach (DataRow item in Query("SELECT Size,Quantity FROM Stock WHERE Article=@login ORDER BY Size",article.Text).Rows)
                    AddLine(item[0].ToString(),item[1].ToString());
            else AddLine("","0");
        }

        void AddLines(string caption,string button)
        {
            var row=new DockPanel();
            var add=ActionButton(button,()=>AddLine("",order?"1":"0"));
            DockPanel.SetDock(add,Dock.Right);
            row.Children.Add(add);
            row.Children.Add(Label(caption,19,true));
            fields.Children.Add(row);
            fields.Children.Add(lines);
        }

        public void AddLine(string key,string qty)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,2)};
            row.Children.Add(Label(order?"Артикул":"Размер"));
            if (order)
            {
                var select=new ComboBox{Width=240,ItemsSource=Query("SELECT Article,Article || ' · ' || Name Caption FROM Products ORDER BY Article").DefaultView,
                    SelectedValuePath="Article",DisplayMemberPath="Caption",SelectedValue=key};
                row.Children.Add(select);
            }
            else row.Children.Add(new TextBox{Text=key,Width=75});
            row.Children.Add(Label(order?"Количество":"На складе"));
            row.Children.Add(new TextBox{Text=qty,Width=75});
            row.Children.Add(ActionButton("Убрать",()=>lines.Children.Remove(row)));
            lines.Children.Add(row);
        }

        void ChooseImage()
        {
            var picker=new OpenFileDialog{Filter="Фото|*.jpg;*.jpeg;*.png;*.bmp"};
            if (picker.ShowDialog(this)!=true) return;
            try { LoadPhoto(picker.FileName); }
            catch (Exception)
            {
                MessageBox.Show(this,"Выберите доступный файл JPG, PNG или BMP.","Ошибка чтения фотографии",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }

        public void LoadPhoto(string path)
        {
            using var input=File.OpenRead(path);
            var source=BitmapFrame.Create(input,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
            var scale=Math.Min(1,Math.Min(300d/source.PixelWidth,200d/source.PixelHeight));
            replacement=new TransformedBitmap(source,new ScaleTransform(scale,scale));
            preview.Source=replacement;
        }

        void Submit(bool delete)
        {
            if (delete && MessageBox.Show(this,"Удалить "+(order?"заказ № "+Value("Id"):"товар "+Value("Article"))+
                "? Восстановить запись через программу нельзя.","Подтверждение удаления",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            try
            {
                Apply(delete);
                MessageBox.Show(this,delete?"Запись удалена.":"Изменения сохранены.","Операция выполнена",MessageBoxButton.OK,MessageBoxImage.Information);
                DialogResult=true;
            }
            catch (Exception ex)
            {
                var hint=ex is SqliteException ? "Проверьте уникальность артикула и доступ к файлу базы. " : "";
                MessageBox.Show(this,hint+ex.Message,"Не удалось изменить запись",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }

        SqliteTransaction tx;
        object Sql(string sql,params object[] values)
        {
            using var cmd=tx.Connection.CreateCommand();
            cmd.Transaction=tx;
            cmd.CommandText=sql;
            for (int i=0;i<values.Length;i++)
                cmd.Parameters.AddWithValue("@p"+i,values[i]??DBNull.Value);
            return cmd.ExecuteScalar();
        }

        public void Apply(bool delete)
        {
            if (!shop.Admin) throw new UnauthorizedAccessException("Войдите как администратор.");
            using var db=new SqliteConnection(new SqliteConnectionStringBuilder{
                DataSource=Path.Combine(Root,"Obuv.db"),Mode=SqliteOpenMode.ReadWrite,ForeignKeys=true,DefaultTimeout=3}.ToString());
            db.Open();
            using var transaction=db.BeginTransaction();
            tx=transaction;
            string fresh=null;
            bool cleanup=false;
            try
            {
                if (order) SaveOrder(delete);
                else
                {
                    if (!delete && replacement!=null)
                    {
                        fresh=Guid.NewGuid().ToString("N")+".png";
                        var png=new PngBitmapEncoder();
                        png.Frames.Add(BitmapFrame.Create(replacement));
                        using var stream=File.Create(Path.Combine(Root,"Images",fresh));
                        png.Save(stream);
                    }
                    SaveProduct(delete,fresh);
                    cleanup=(delete || fresh!=null) && OldPhoto!="" && Path.GetFileName(OldPhoto)==OldPhoto &&
                        !new[]{"picture.png","Icon.png","Icon.ico","Icon.JPG"}.Contains(OldPhoto,StringComparer.OrdinalIgnoreCase) &&
                        Sql("SELECT 1 FROM Products WHERE Photo=@p0 COLLATE NOCASE",OldPhoto)==null;
                }
                transaction.Commit();
            }
            catch
            {
                if (fresh!=null) File.Delete(Path.Combine(Root,"Images",fresh));
                throw;
            }
            // Старый файл нужен до успешной фиксации всех строк в БД.
            if (cleanup)
            {
                try { File.Delete(Path.Combine(Root,"Images",OldPhoto)); }
                catch (Exception) { MessageBox.Show(this,"Запись сохранена. Закройте старое фото и удалите его из Images вручную: "+OldPhoto,"Файл занят",MessageBoxButton.OK,MessageBoxImage.Warning); }
            }
        }

        static int Number(string text,int min,int max,string name)
        {
            if (!int.TryParse(text,out int n) || n<min || n>max)
                throw new ArgumentException($"{name} — введите целое число от {min} до {max}.");
            return n;
        }

        void SaveProduct(bool delete,string fresh)
        {
            string key=article.Text.Trim();
            if (delete)
            {
                if (Sql("SELECT 1 FROM OrderItems WHERE Article=@p0",key)!=null)
                    throw new ArgumentException("Товар входит в заказ. Удаление запрещено. Проверьте состав заказов.");
                Sql("DELETE FROM Stock WHERE Article=@p0",key);
                Sql("DELETE FROM Products WHERE Article=@p0",key);
                return;
            }
            if (key=="" || productName.Text.Trim()=="" || description.Text.Trim()=="")
                throw new ArgumentException("Заполните артикул, название и описание товара.");
            if (!decimal.TryParse(price.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)
                || amount<0 || amount>long.MaxValue/100m || decimal.Round(amount,2)!=amount)
                throw new ArgumentException("Укажите неотрицательную цену с точностью до копеек, например 1250,50.");
            int sale=Number(discount.Text,0,100,"Скидка");
            var stock=new System.Collections.Generic.Dictionary<int,int>();
            foreach (StackPanel row in lines.Children)
            {
                int size=Number(((TextBox)row.Children[1]).Text,1,200,"Размер");
                int qty=Number(((TextBox)row.Children[3]).Text,0,int.MaxValue,"Остаток");
                if (!stock.TryAdd(size,qty)) throw new ArgumentException("Укажите каждый размер только один раз.");
            }
            if (stock.Count==0) throw new ArgumentException("Добавьте хотя бы один размер с остатком.");
            int low=stock.Keys.Min();
            int high=stock.Keys.Max();
            if (original!=null)
            {
                low=Math.Min(low,Convert.ToInt32(original["MinSize"]));
                high=Math.Max(high,Convert.ToInt32(original["MaxSize"]));
            }
            string statement=original==null?
                @"INSERT INTO Products(Article,Name,UnitId,PriceKopecks,SupplierId,ManufacturerId,CategoryId,Discount,MinSize,MaxSize,Description,Photo,Id)
                  VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,(SELECT COALESCE(MAX(Id),0)+1 FROM Products))":
                @"UPDATE Products SET Name=@p1,UnitId=@p2,PriceKopecks=@p3,SupplierId=@p4,ManufacturerId=@p5,
                  CategoryId=@p6,Discount=@p7,MinSize=@p8,MaxSize=@p9,Description=@p10,Photo=@p11 WHERE Article=@p0";
            Sql(statement,key,productName.Text.Trim(),unit.SelectedValue,(long)(amount*100),supplierBox.SelectedValue,
                maker.SelectedValue,category.SelectedValue,sale,low,high,description.Text.Trim(),fresh??(OldPhoto==""?null:OldPhoto));
            Sql("DELETE FROM Stock WHERE Article=@p0",key);
            foreach (var item in stock) Sql("INSERT INTO Stock VALUES(@p0,@p1,@p2)",key,item.Key,item.Value);
        }
    }
}
