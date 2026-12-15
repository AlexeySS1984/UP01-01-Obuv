using System;
using System.Data;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Obuv;

public partial class Shop
{
    sealed partial class Editor
    {
        public void Sample(string value)
        {
            if (order)
            {
                lines.Children.Clear();
                AddLine("TEST-01",value);
                return;
            }
            article.Text="TEST-01";
            productName.Text="Ботинки";
            description.Text="Демисезонные ботинки";
            price.Text=value;
            discount.Text="10";
            lines.Children.Clear();
            AddLine("39","5");
            AddLine("40","2");
        }
    }

    async Task Exercise(Func<string,Window,Task> shot,Action<bool,string> require)
    {
        DataRow Product() => Query("SELECT * FROM Catalog WHERE Article='TEST-01'").Rows[0];
        DataRow Order() => Query("SELECT * FROM Orders ORDER BY Id DESC").Rows[0];
        void Reject(Editor editor,bool delete,string test)
        {
            try { editor.Apply(delete); }
            catch (ArgumentException) { require(true,test); return; }
            throw new Exception(test);
        }
        var existing=new Editor(this,true,Query("SELECT * FROM Orders WHERE Id=1").Rows[0]);
        require(existing.Volume()>0,"Existing order lines loaded");
        existing.Close();
        var add=new Editor(this,false,null);
        add.Sample("-10");
        Reject(add,false,"Negative price rejected");
        add.Sample("1200,55");
        add.LoadPhoto(Path.Combine(Root,"Images","1.jpg"));
        add.Show();
        await shot("newProduct",add);
        add.Apply(false);
        add.Close();
        Refresh();
        require(rows.Children.Count==31 && (long)Product()["Id"]==31 && (long)Product()["Total"]==7,"Product added");
        string old=Path.Combine(Root,"Images",Product()["Photo"].ToString());
        var photo=Picture(Product()["Photo"].ToString(),150).Source as System.Windows.Media.Imaging.BitmapSource;
        require(photo.PixelWidth<=300 && photo.PixelHeight<=200,"Photo bounds");
        var edit=new Editor(this,false,Product());
        edit.Sample("1250,99");
        edit.LoadPhoto(Path.Combine(Root,"Images","2.jpg"));
        edit.Show();
        await shot("editProduct",edit);
        edit.Apply(false);
        edit.Close();
        require(!File.Exists(old) && (long)Product()["PriceKopecks"]==125099,"Replaced photo and price");
        var create=new Editor(this,true,null);
        create.Sample("0");
        Reject(create,false,"Zero quantity rejected");
        create.Sample("3");
        create.Show();
        await shot("newOrder",create);
        require(create.Volume()>0,"Library integrated");
        create.Apply(false);
        create.Close();
        ShowPage(true);
        require(rows.Children.Count==11,"Order added");
        Reject(new Editor(this,false,Product()),true,"Referenced product protected");
        var change=new Editor(this,true,Order());
        change.Sample("8");
        change.Show();
        await shot("editOrder",change);
        change.Apply(false);
        change.Close();
        require((long)Query("SELECT Quantity FROM OrderItems WHERE Article='TEST-01'").Rows[0][0]==8,"Order updated");
        new Editor(this,true,Order()).Apply(true);
        Refresh(true);
        require(rows.Children.Count==10,"Order deleted");
        new Editor(this,false,Product()).Apply(true);
        ShowPage(false);
        require(rows.Children.Count==30 && Query("PRAGMA foreign_key_check").Rows.Count==0,"Product deleted and links valid");
    }
}

