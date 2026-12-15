using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Obuv;

public partial class Shop
{
    async Task Check(string folder)
    {
        void Require(bool ok,string test)
        {
            if (!ok) throw new InvalidOperationException(test);
            File.AppendAllText(Path.Combine(folder,"checks.txt"),test+" OK\n");
        }
        async Task Shot(string name)
        {
            await Task.Delay(320);
            UpdateLayout();
            var view = (FrameworkElement)Content;
            var bitmap = new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var output = File.Create(Path.Combine(folder,name+".png"));
            encoder.Save(output);
        }
        try
        {
            File.WriteAllText(Path.Combine(folder,"checks.txt"),"");
            await Shot("login");
            login.Text = "test";
            password.Password = "invalid";
            SignIn();
            Require(role=="" && notice.Text.StartsWith("Неверный"),"Invalid login");
            await Shot("invalid");
            Open("Гость","Гость");
            Require(rows.Children.Count==30 && search.Parent==null,"Guest");
            await Shot("guest");
            Start();
            foreach (var line in File.ReadAllLines(Path.Combine(folder,"accounts.tmp")))
            {
                var fields = line.Split('|');
                login.Text = fields[0];
                password.Password = fields[1];
                SignIn();
                Require(role==fields[2] && rows.Children.Count==30 && (search.Parent!=null)==staff,login.Text);
                if (!staff) await Shot("client");
                if (role=="Менеджер")
                {
                    sort.SelectedIndex = 3;
                    Require(((Border)rows.Children[0]).Background==Brushes.LightBlue,"Zero stock");
                    await Shot("manager");
                    ShowPage(true);
                    Require(rows.Children.Count==10,"Orders");
                    await Shot("orders");
                    ShowPage(false);
                    supplier.SelectedIndex = 1;
                    Require(rows.Children.Count>0 && rows.Children.Count<30,"Supplier");
                    search.Text = "zzzzzz";
                    Require(count.Text.Contains(" 0 из"),"Empty search");
                }
                if (role=="Администратор")
                {
                    sort.SelectedIndex = 4;
                    Require(((Border)rows.Children[0]).Background==Brushes.SeaGreen,"Discount");
                    await Shot("admin");
                    search.Text = "D364R4";
                    Require(rows.Children.Count==1,"Search by article");
                }
                Start();
                Require(role=="" && password.Password=="","Logout");
            }
            File.AppendAllText(Path.Combine(folder,"checks.txt"),"PASS");
        }
        catch (Exception e) { File.AppendAllText(Path.Combine(folder,"checks.txt"),e.ToString()); }
        Close();
    }
}
