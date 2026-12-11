# Clicks

Farenin sol ve sağ tuşuna kaç kez basıldığını sayan küçük bir Windows aracı. Yeni bir farenin tuşlarının ne kadar kullanıldığını, üreticinin bildirdiği tıklama ömrüyle karşılaştırmak için yazıldı.

- Görev çubuğunda saatin yanında durur; simgenin üzerine gelince sol ve sağ tık sayıları görünür.
- Simgeye tıklayınca sayıları, sayımın başladığı tarihi ve günlük ortalamayı gösteren küçük bir pencere açılır.
- Windows ile birlikte açılır ve sayımı kaldığı yerden sürdürür (menüden kapatılabilir).
- Sağ tık menüsünden sayaçlar sıfırlanabilir.

Yalnızca tıklama **sayısı** tutulur. Tıklanan yer, açık pencereler ya da yazılan hiçbir şey kaydedilmez. Program internete bağlanmaz.

## İndirme ve kullanım

1. [Sürümler](https://github.com/berquai/clicks/releases/latest) sayfasından `clicks.exe` dosyasını indirin.
2. Çift tıklayarak çalıştırın. Program kendini `%LOCALAPPDATA%\Programs\clicks` klasörüne kopyalar, Windows açılışına ekler ve saatin yanına yerleşir.

Program imzalı olmadığı için Windows ilk açılışta "Windows bilgisayarınızı korudu" uyarısı gösterebilir: **Ek bilgi → Yine de çalıştır**.

Sayılar `%APPDATA%\clicks\sayac.txt` dosyasında tutulur ve 10 saniyede bir, ayrıca bilgisayar kapanırken kaydedilir.

Yeni bir sürümü çalıştırmadan önce eski sürümden menüdeki **Çıkış** ile çıkın.

## Kaldırma

1. Menüden **Windows açılınca başlat** işaretini kaldırın ve **Çıkış** deyin.
2. `%LOCALAPPDATA%\Programs\clicks` klasörünü silin (sayıları da silmek isterseniz `%APPDATA%\clicks` klasörünü de).

## Derleme

Ek bir şey kurmak gerekmez; Windows'ta bulunan .NET Framework C# derleyicisi kullanılır:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

© 2026 Berkay Çelik · [berkaycelik.net](https://berkaycelik.net/uygulamalar.html#clicks) · info@berkaycelik.net
