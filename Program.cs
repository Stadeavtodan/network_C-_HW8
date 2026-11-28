using Microsoft.Playwright;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

Console.OutputEncoding = Encoding.UTF8;

const string baseUrl = "https://infoshina.com.ua/uk/shiny";

var products = new List<Product>();
var seenArticles = new HashSet<string>();

using var playwright = await Playwright.CreateAsync();

await using var browser = await playwright.Chromium.LaunchAsync(
    new BrowserTypeLaunchOptions
    {
        Headless = false,
        ExecutablePath = @"C:\Program Files\Google\Chrome\Application\chrome.exe"
    });

var context = await browser.NewContextAsync(
    new BrowserNewContextOptions
    {
        Locale = "uk-UA"
    });

var page = await context.NewPageAsync();

Console.WriteLine("Відкриваю InfoShina...");

await page.GotoAsync(baseUrl, new PageGotoOptions
{
    WaitUntil = WaitUntilState.DOMContentLoaded,
    Timeout = 60000
});


Console.WriteLine("Коли каталог товарів відкриється, ENTER");

Console.ReadLine();

var firstCards = page.Locator(
    "div[class*='ProductCard_content_wrap']"
);

if (await firstCards.CountAsync() == 0)
{
    Console.WriteLine("Товари поки не знайдені, натисни ENTER ще раз");
    Console.ReadLine();
}

if (await firstCards.CountAsync() == 0)
{
    Console.WriteLine("Каталог недоступний");
    return;
}

for (int pageNumber = 1; ; pageNumber++)
{
    string url = pageNumber == 1
        ? baseUrl
        : $"{baseUrl}?start={pageNumber}";

    Console.WriteLine();
    Console.WriteLine($"Сторінка {pageNumber}: {url}");

    if (pageNumber > 1)
    {
        await page.GotoAsync(url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 60000
        });
    }

    var cards = page.Locator(
        "div[class*='ProductCard_content_wrap']"
    );

    int count = await cards.CountAsync();

    if (count == 0)
    {
        Console.WriteLine("Карток товарів не знайдено");
        Console.WriteLine($"Заголовок: {await page.TitleAsync()}");
        break;
    }

    int added = 0;

    for (int i = 0; i < count; i++)
    {
        var card = cards.Nth(i);

        var nameNode = card.Locator(
            "a[class*='ProductCard_name']"
        );

        if (await nameNode.CountAsync() == 0)
            continue;

        string manufacturer = "";

        var manufacturerNode = nameNode.Locator("span").First;

        if (await manufacturerNode.CountAsync() > 0)
        {
            manufacturer = Clean(
                await manufacturerNode.InnerTextAsync()
            );
        }

        string name = await nameNode.EvaluateAsync<string>(
            @"el => {
                const clone = el.cloneNode(true);
                clone.querySelector('span')?.remove();
                return clone.textContent.trim();
            }"
        );

        name = Clean(name);

        string article = "";

        var skuNode = card.Locator(
            "div[class*='Sku_wrap']"
        );

        if (await skuNode.CountAsync() > 0)
        {
            string skuText = Clean(
                await skuNode.InnerTextAsync()
            );

            article = Regex.Match(
                skuText,
                @"\d+"
            ).Value;
        }

        string price = "";

        var priceNode = card.Locator(
            "div[class*='Price_discounted']"
        );

        if (await priceNode.CountAsync() > 0)
        {
            price = Clean(
                await priceNode.InnerTextAsync()
            );
        }

        if (!string.IsNullOrEmpty(article))
        {
            if (!seenArticles.Add(article))
                continue;
        }

        products.Add(new Product
        {
            Manufacturer = manufacturer,
            Name = name,
            Price = price,
            Article = article
        });

        added++;
    }

    Console.WriteLine(
        $"Знайдено карток: {count}"
    );

    Console.WriteLine(
        $"Додано товарів: {added}"
    );

    Console.WriteLine(
        $"Загалом: {products.Count}"
    );

    await SaveCsv(products);

    await Task.Delay(1500);
}

await SaveCsv(products);

Console.WriteLine();
Console.WriteLine("================================");
Console.WriteLine("ПАРСИНГ ЗАВЕРШЕНО");
Console.WriteLine($"Всього товарів: {products.Count}");
Console.WriteLine("CSV: infoshina_products.csv");
Console.WriteLine("================================");

await browser.CloseAsync();

static string Clean(string? value)
{
    return HtmlEntity.DeEntitize(value ?? "")
        .Replace('\u00A0', ' ')
        .Trim();
}

static string Csv(string? value)
{
    return "\"" +
        (value ?? "").Replace("\"", "\"\"") +
        "\"";
}

static async Task SaveCsv(List<Product> products)
{
    var csv = new StringBuilder();

    csv.AppendLine("Виробник;Назва;Ціна;Артикул");

    foreach (var p in products)
    {
        csv.AppendLine(string.Join(";",
            Csv(p.Manufacturer),
            Csv(p.Name),
            Csv(p.Price),
            Csv(p.Article)
        ));
    }

    await File.WriteAllTextAsync(
        "infoshina_products.csv",
        csv.ToString(),
        new UTF8Encoding(true)
    );
}

class Product
{
    public string Manufacturer { get; set; } = "";
    public string Name { get; set; } = "";
    public string Price { get; set; } = "";
    public string Article { get; set; } = "";
}
