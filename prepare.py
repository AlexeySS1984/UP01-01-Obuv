from pathlib import Path
import sqlite3
import hashlib
import os
import openpyxl

root = Path(__file__).parent
def read(name, skip=1):
    book = openpyxl.load_workbook(next((root/'Import').glob(name+'*.xlsx')), data_only=True)
    return [tuple(x.strip() if isinstance(x,str) else x for x in row)
            for row in list(book.active.values)[skip:] if row[0] is not None]

db = sqlite3.connect(':memory:')
db.executescript("""
PRAGMA foreign_keys=ON;
CREATE TABLE Roles(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Users(Id INTEGER PRIMARY KEY, RoleId INTEGER NOT NULL REFERENCES Roles,
 FullName TEXT NOT NULL, Login TEXT UNIQUE NOT NULL COLLATE NOCASE, Salt BLOB NOT NULL, PasswordHash BLOB NOT NULL);
CREATE TABLE Suppliers(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Manufacturers(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Categories(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Units(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Products(Article TEXT PRIMARY KEY NOT NULL, Name TEXT NOT NULL,
 UnitId INTEGER NOT NULL REFERENCES Units, PriceKopecks INTEGER NOT NULL CHECK(PriceKopecks>=0),
 SupplierId INTEGER NOT NULL REFERENCES Suppliers, ManufacturerId INTEGER NOT NULL REFERENCES Manufacturers,
 CategoryId INTEGER NOT NULL REFERENCES Categories, Discount INTEGER NOT NULL CHECK(Discount BETWEEN 0 AND 100),
 MinSize INTEGER NOT NULL, MaxSize INTEGER NOT NULL CHECK(MaxSize>=MinSize), Description TEXT NOT NULL, Photo TEXT, Id INTEGER NOT NULL UNIQUE);
CREATE TABLE Stock(Article TEXT NOT NULL REFERENCES Products, Size INTEGER NOT NULL CHECK(Size>0),
 Quantity INTEGER NOT NULL CHECK(Quantity>=0), PRIMARY KEY(Article,Size));
CREATE TABLE PickupPoints(Id INTEGER PRIMARY KEY, Address TEXT NOT NULL);
CREATE TABLE Statuses(Id INTEGER PRIMARY KEY, Name TEXT UNIQUE NOT NULL);
CREATE TABLE Orders(Id INTEGER PRIMARY KEY, OrderedOn TEXT, DeliveryOn TEXT NOT NULL, PointId INTEGER NOT NULL REFERENCES PickupPoints,
 UserId INTEGER NOT NULL REFERENCES Users, PickupCode TEXT NOT NULL, StatusId INTEGER NOT NULL REFERENCES Statuses,
 OriginalInvalidDate TEXT, CHECK(OrderedOn IS NOT NULL OR OriginalInvalidDate IS NOT NULL));
CREATE TABLE OrderItems(OrderId INTEGER NOT NULL REFERENCES Orders, Article TEXT NOT NULL REFERENCES Products,
 Quantity INTEGER NOT NULL CHECK(Quantity>0), PRIMARY KEY(OrderId,Article));
CREATE VIEW Catalog AS SELECT p.*, c.Name Category, m.Name Manufacturer, s.Name Supplier, u.Name Unit,
 (SELECT SUM(Quantity) FROM Stock WHERE Article=p.Article) Total,
 (SELECT group_concat(Size || ' — ' || Quantity, ', ') FROM (SELECT Size,Quantity FROM Stock WHERE Article=p.Article ORDER BY Size)) Sizes
 FROM Products p JOIN Categories c ON c.Id=p.CategoryId JOIN Manufacturers m ON m.Id=p.ManufacturerId
 JOIN Suppliers s ON s.Id=p.SupplierId JOIN Units u ON u.Id=p.UnitId;
""")
def add(table,*values):
    marks = ','.join('?' for _ in values)
    return db.execute(f'INSERT INTO {table} VALUES ({marks})',values).lastrowid

def lookup(table,value):
    row = db.execute(f'SELECT Id FROM {table} WHERE Name=?',(value,)).fetchone()
    return row[0] if row else add(table,None,value)

for role,name,login,password in read('user'):
    salt = os.urandom(16)
    digest = hashlib.pbkdf2_hmac('sha256',password.encode(),salt,150000)
    add('Users',None,lookup('Roles',role),name,login,salt,digest)
for i,row in enumerate(read('Пункты',0),1):
    add('PickupPoints',i,row[0])
seen = {}
for code,name,unit,price,supplier,maker,category,discount,span,size,count,description,photo in read('Tovar'):
    low,high = map(int,span.split('-'))
    assert low<=size<=high
    item = (code,name,lookup('Units',unit),round(price*100),lookup('Suppliers',supplier),
            lookup('Manufacturers',maker),lookup('Categories',category),discount,low,high,description,photo)
    if code not in seen:
        add('Products',*item,len(seen)+1)
        seen[code] = item
    assert seen[code]==item
    add('Stock',code,size,count)
for number,items,date,delivery,point,person,token,status,*rest in read('Заказ'):
    [(uid,)] = db.execute('SELECT Id FROM Users WHERE FullName=?',(person,)).fetchall()
    bad = isinstance(date,str)
    add('Orders',number,None if bad else date.date().isoformat(),delivery.date().isoformat(),point,uid,str(token),
        lookup('Statuses',status),date if bad else None)
    pairs = [x.strip() for x in items.split(',')]
    assert len(pairs)%2==0
    for i in range(0,len(pairs),2):
        add('OrderItems',number,pairs[i],int(pairs[i+1]))
db.commit()
lines = list(db.iterdump())
# Create every table before inserting dependent rows.
sql = ['PRAGMA foreign_keys=ON;','BEGIN TRANSACTION;','PRAGMA defer_foreign_keys=ON;']
sql += [x for x in lines if x.startswith('CREATE TABLE')]
sql += [x for x in lines if x.startswith(('INSERT','CREATE VIEW'))]
sql += ['COMMIT;','PRAGMA foreign_key_check;']
script = '\n'.join(sql)
test = sqlite3.connect(':memory:')
test.executescript(script)
assert not test.execute('pragma foreign_key_check').fetchall()
assert test.execute('pragma integrity_check').fetchone()==('ok',)
for table in ['Products','Stock','Users','PickupPoints','Orders','OrderItems']:
    print(table,test.execute('SELECT count(*) FROM '+table).fetchone()[0])
print(test.execute('SELECT sum(Total),max(Sizes) FROM Catalog').fetchone())
(root/'Obuv.sql').write_text(script,encoding='utf8')
with sqlite3.connect(root/'Obuv.db') as target:
    test.backup(target)


