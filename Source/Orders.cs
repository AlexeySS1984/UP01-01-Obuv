using System;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WSUniversalLib;

namespace Obuv;

public partial class Shop
{
    sealed partial class Editor
    {
        void OrderFields()
        {
            if (original!=null) Field("Номер заказа",Label(Value("Id"),18,true));
            Options("Статус заказа",status,"SELECT Id,Name Caption FROM Statuses ORDER BY Name DESC","StatusId");
            if (original==null) status.SelectedValue=Query("SELECT Id FROM Statuses WHERE Name='Новый'").Rows[0][0];
            Options("Пункт выдачи",point,"SELECT Id,Address Caption FROM PickupPoints ORDER BY Id","PointId");
            Options("Получатель",user,"SELECT Id,FullName || ' · ' || Login Caption FROM Users ORDER BY FullName","UserId");
            code.Text=Value("PickupCode",Random.Shared.Next(100,1000).ToString());
            Field("Код получения",code);
            created.SelectedDate=original==null?DateTime.Today:original.IsNull("OrderedOn")?null:DateTime.Parse(Value("OrderedOn"));
            delivery.SelectedDate=original==null?DateTime.Today.AddDays(1):DateTime.Parse(Value("DeliveryOn"));
            Field("Дата заказа",created);
            Field("Дата выдачи",delivery);
            if (original!=null && original.IsNull("OrderedOn"))
                fields.Children.Add(Label("В источнике указано "+Value("OriginalInvalidDate")+". Уточните дату заказа."));
            AddLines("Состав заказа","Добавить позицию");
            if (original==null) AddLine("","1");
            else
                foreach (DataRow item in Query("SELECT Article,Quantity FROM OrderItems WHERE OrderId=@login",Value("Id")).Rows)
                    AddLine(item[0].ToString(),item[1].ToString());
            fields.Children.Add(ActionButton("Рассчитать объём закупки",Calculate));
        }

        System.Collections.Generic.Dictionary<string,int> Items()
        {
            var items=new System.Collections.Generic.Dictionary<string,int>();
            foreach (StackPanel row in lines.Children)
            {
                string key=((ComboBox)row.Children[1]).SelectedValue as string;
                int quantity=Number(((TextBox)row.Children[3]).Text,1,int.MaxValue,"Количество");
                if (string.IsNullOrEmpty(key) || !items.TryAdd(key,quantity))
                    throw new ArgumentException("Выберите артикул в каждой строке. Объедините повторяющиеся позиции.");
            }
            if (items.Count==0) throw new ArgumentException("Добавьте хотя бы одну позицию заказа.");
            return items;
        }

        public long Volume()
        {
            long sum=0;
            foreach (var item in Items())
            {
                var r=Query("SELECT * FROM Products WHERE Article=@login",item.Key).Rows[0];
                int n=Calculation.GetQuantityForOrder(Convert.ToInt32(r["CategoryId"]),Convert.ToInt32(r["SupplierId"]),
                    item.Value,Convert.ToSingle(r["PriceKopecks"])/100f,Convert.ToSingle(r["Discount"]));
                if (n<0) throw new ArgumentException("Проверьте цену, поставщика, категорию и количество для "+item.Key);
                sum+=n;
            }
            return sum;
        }

        void Calculate()
        {
            try { MessageBox.Show(this,$"Для заказа требуется {Volume()} усл. ед. с учётом потерь.","Объём закупки",MessageBoxButton.OK,MessageBoxImage.Information); }
            catch (Exception ex) { MessageBox.Show(this,ex.Message,"Ошибка расчёта",MessageBoxButton.OK,MessageBoxImage.Warning); }
        }

        void SaveOrder(bool delete)
        {
            object id=original?["Id"]??Sql("SELECT COALESCE(MAX(Id),0)+1 FROM Orders");
            if (delete)
            {
                Sql("DELETE FROM OrderItems WHERE OrderId=@p0",id);
                Sql("DELETE FROM Orders WHERE Id=@p0",id);
                return;
            }
            if (!created.SelectedDate.HasValue || !delivery.SelectedDate.HasValue || delivery.SelectedDate<created.SelectedDate)
                throw new ArgumentException("Выберите обе даты. Дата выдачи не может быть раньше даты заказа.");
            if (string.IsNullOrWhiteSpace(code.Text) || !code.Text.Trim().All(char.IsDigit))
                throw new ArgumentException("Введите код получения цифрами.");
            var items=Items();
            string sql=original==null?
                "INSERT INTO Orders(Id,OrderedOn,DeliveryOn,PointId,UserId,PickupCode,StatusId) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6)":
                "UPDATE Orders SET OrderedOn=@p1,DeliveryOn=@p2,PointId=@p3,UserId=@p4,PickupCode=@p5,StatusId=@p6 WHERE Id=@p0";
            Sql(sql,id,created.SelectedDate.Value.ToString("yyyy-MM-dd"),delivery.SelectedDate.Value.ToString("yyyy-MM-dd"),
                point.SelectedValue,user.SelectedValue,code.Text.Trim(),status.SelectedValue);
            Sql("DELETE FROM OrderItems WHERE OrderId=@p0",id);
            foreach (var item in items) Sql("INSERT INTO OrderItems VALUES(@p0,@p1,@p2)",id,item.Key,item.Value);
        }
    }
}
