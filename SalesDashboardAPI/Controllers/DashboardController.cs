using Microsoft.AspNetCore.Mvc;
using SalesDashboardAPI.Data;
using SalesDashboardAPI.Models;
using CsvHelper;
using System.Globalization;

namespace SalesDashboardAPI.Controllers
{
    public class DashboardController : Controller
    {
        private readonly AppDbContext _context;

        public DashboardController(AppDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> UploadCSV(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest();

            _context.Sales.RemoveRange(_context.Sales);
            await _context.SaveChangesAsync();

            using var reader = new StreamReader(file.OpenReadStream());

            var config = new CsvHelper.Configuration.CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HeaderValidated = null,
                MissingFieldFound = null
            };

            using var csv = new CsvReader(reader, config);

            csv.Read();
            csv.ReadHeader();

            var list = new List<Sales>();

            while (csv.Read())
            {
                try
                {
                    var qty = csv.GetField<int>("Quantity");
                    var price = csv.GetField<decimal>("Price");

                    list.Add(new Sales
                    {
                        OrderDate = csv.GetField<DateTime>("OrderDate"),
                        Region = csv.GetField<string>("Region"),
                        Category = csv.GetField<string>("Category"),
                        Quantity = qty,
                        Price = price,
                        TotalSales = qty * price
                    });
                }
                catch { }
            }

            await _context.Sales.AddRangeAsync(list);
            await _context.SaveChangesAsync();

            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> ResetData()
        {
            _context.Sales.RemoveRange(_context.Sales);
            await _context.SaveChangesAsync();
            return Ok();
        }

        public JsonResult HasData() => Json(_context.Sales.Any());

       
        public JsonResult GetMetrics()
        {
            if (!_context.Sales.Any())
                return Json(new { totalRevenue = 0, totalOrders = 0, topRegion = "-", topProduct = "-" });

            return Json(new
            {
                totalRevenue = _context.Sales.Sum(x => x.TotalSales),
                totalOrders = _context.Sales.Count(),

                topRegion = _context.Sales
                    .GroupBy(x => x.Region)
                    .OrderByDescending(g => g.Sum(x => x.TotalSales))
                    .Select(g => g.Key)
                    .FirstOrDefault(),

                topProduct = _context.Sales
                    .GroupBy(x => x.Category)
                    .OrderByDescending(g => g.Sum(x => x.TotalSales))
                    .Select(g => g.Key)
                    .FirstOrDefault()
            });
        }

        public JsonResult SalesByRegion()
        {
            return Json(_context.Sales
                .GroupBy(x => x.Region)
                .Select(g => new { region = g.Key, total = g.Sum(x => x.TotalSales) }));
        }

        public JsonResult MonthlySales()
        {
            return Json(_context.Sales
                .GroupBy(x => x.OrderDate.Month)
                .Select(g => new { month = g.Key, total = g.Sum(x => x.TotalSales) }));
        }

        public JsonResult CategorySales()
        {
            return Json(_context.Sales
                .GroupBy(x => x.Category)
                .Select(g => new { category = g.Key, total = g.Sum(x => x.TotalSales) }));
        }


        public JsonResult Forecast()
        {
            var monthly = _context.Sales
                .GroupBy(x => x.OrderDate.Month)
                .Select(g => g.Sum(x => x.TotalSales))
                .ToList();

            var avg = monthly.Any() ? monthly.Average() : 0;

            return Json(new List<decimal>
            {
                avg,
                avg * 1.1m,
                avg * 1.2m
            });
        }

        public JsonResult Heatmap()
        {
            return Json(_context.Sales
                .Select(x => new
                {
                    x.Quantity,
                    x.TotalSales
                }));
        }
    }
}