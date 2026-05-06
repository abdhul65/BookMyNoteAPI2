//using BookmyNoteAPI.Services;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Mvc;
using MimeKit;
using MongoDB.Driver;
//using BookmyNoteAPI.Services;


namespace BookmyNoteAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly IMongoCollection<ProductDetails> _ProductCollection;
        private readonly IMongoCollection<Products> _MobileProductsCollection;
        private readonly IMongoCollection<PurchasePayload> _PurchaseCollection;
        private readonly Cloudinary _cloudinary;
        private static readonly List<ImageItem> _images = new();
       // private readonly ProductService _productService;

        public ProductsController(IConfiguration configuration)
        {
            var connectionString = configuration["MongoDb:ConnectionString"];
            var databaseName = configuration["MongoDb:DatabaseName"];
            var collectionName = configuration["MongoDb:ProductCollection"];
            var VendorProductscollectionName = configuration["MongoDb:MobileProductVendorCollection"];
            var PurchasescollectionName = configuration["MongoDb:PurchaseCollection"];
            var client = new MongoClient(connectionString);
            var database = client.GetDatabase(databaseName);

            _ProductCollection = database.GetCollection<ProductDetails>(collectionName);
            _MobileProductsCollection = database.GetCollection<Products>(VendorProductscollectionName);
            _PurchaseCollection = database.GetCollection<PurchasePayload>(PurchasescollectionName);
            var account = new Account(
                configuration["Cloudinary:CloudName"],
                configuration["Cloudinary:ApiKey"],
                configuration["Cloudinary:ApiSecret"]
            );
            _cloudinary = new Cloudinary(account);
           // _productService = productService;
        }

        private static readonly string[] Summaries =
        [
            "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
        ];

        [HttpGet(Name = "GetWeatherForecast1")]
        public IEnumerable<WeatherForecast> Get1()
        {
            int a = 10;
            object obj = a;
            int b = (int)obj;
            return Enumerable.Range(1, 5).Select(index => new WeatherForecast
            {
                Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                TemperatureC = Random.Shared.Next(-20, 55),
                Summary = Summaries[Random.Shared.Next(Summaries.Length)]
            })
            .ToArray();
        }

         //✅ INSERT
        [HttpPost("ProductEntry")]
        public async Task<IActionResult> ProductEntry(ProductDetails product)
        {
            product.InStock = true;

            await _ProductCollection.InsertOneAsync(product);

            return Ok("Product inserted successfully");
        }

        [HttpPost("MobileVendorProductRegister")]
        public async Task<IActionResult> MobileVendorProductRegister(Products prodRegister)
        {

            await _MobileProductsCollection.InsertOneAsync(prodRegister);

            return Ok("User inserted successfully");
        }

        [HttpPost("MobileVendorEditProduct")]
        public async Task<IActionResult> MobileVendorEditProduct([FromBody] Products prodRegister)
        {
            var update = Builders<Products>.Update
             .Set(x => x.name, prodRegister.name)
             .Set(x => x.price, prodRegister.price)
             .Set(x => x.oldPrice, prodRegister.oldPrice)
             .Set(x => x.category, prodRegister.category)
             .Set(x => x.from, prodRegister.from)
             .Set(x => x.unit, prodRegister.unit)
             .Set(x => x.unitStock, prodRegister.unitStock)
             .Set(x => x.stockDate, prodRegister.stockDate)
              .Set(x => x.inStock, prodRegister.inStock)
               .Set(x => x.Imagespath, prodRegister.Imagespath)
                .Set(x => x.hasImage, prodRegister.hasImage);

            var result = await _MobileProductsCollection.UpdateOneAsync(
                x => x.productid == prodRegister.productid,  // ← filter by email (single condition)
                update
            );


            return Ok("Product edited");

        }
        [HttpGet("FetchAllProducts")]
        public async Task<IActionResult> FetchAllProducts(string shopid)
        {
            var products = await _MobileProductsCollection.Find(x => x.Shopid == shopid).ToListAsync();
            return Ok(products);
        }

        [HttpGet("FetchAllProductsClient")]
        public async Task<IActionResult> FetchAllProductsClient(string areacode)
        {
            var products = await _MobileProductsCollection.Find(x => x.areacode == areacode).ToListAsync();
            return Ok(products);
        }


        [HttpPost("RegisterPurchase")]
        public async Task<IActionResult> RegisterPurchase([FromBody] PurchasePayload payload)
        {
            try
            {
                await _PurchaseCollection.InsertOneAsync(payload);
                await SendOrderEmail(payload);
                return Ok("Purchase inserted successfully");
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = ex.Message,
                    inner = ex.InnerException?.Message,
                    stack = ex.StackTrace
                });
            }
        }
        [NonAction]
        public async Task SendOrderEmail(PurchasePayload payload)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("Your Shop", "abdhulghaani@gmail.com"));
            message.To.Add(new MailboxAddress(payload.Customername, payload.Customeremailid));
            message.Subject = $"Order Confirmation - {payload.Orderid}";

            var productList = string.Join("<br/>", payload.Product.Select(p =>
                $"{p.Productname} x{p.Qty} = ₹{p.Price * p.Qty}"));

            message.Body = new TextPart("html")
            {
                Text = $@"
            <h2>Order Confirmed!</h2>
            <p><b>Order ID:</b> {payload.Orderid}</p>
            <p><b>Customer:</b> {payload.Customername}</p>
            <p><b>Address:</b> {payload.Customeraddress}</p>
            <p><b>Mobile:</b> {payload.Customernumber}</p>
            <hr/>
            <h3>Products:</h3>
            <p>{productList}</p>
            <hr/>
            <p><b>Delivery:</b> ₹{payload.delivery}</p>
            <p><b>Discount:</b> ₹{payload.Discount}</p>
            <p><b>Total:</b> ₹{payload.allTotal}</p>
            <p><b>Pay Mode:</b> {payload.Paymode}</p>
        "
            };

            using var client = new SmtpClient();
            await client.ConnectAsync("smtp.gmail.com", 587, false);
            await client.AuthenticateAsync("abdhulghaani@gmail.com", "rnezuyeialuuhnna");
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }

        [HttpGet("GetOrdersByShop")]
        public async Task<IActionResult> GetOrdersByShop(string shopId)
        {
            try
            {
                var orders = await _PurchaseCollection
                    .Find(p => p.Product.Any(x => x.Shopid == shopId))
                    .ToListAsync();
                return Ok(orders);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
        [HttpPost("upload")]
        public async Task<IActionResult> Upload(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file provided.");

            using var stream = file.OpenReadStream();

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = "uploads"
            };

            var result = await _cloudinary.UploadAsync(uploadParams);

            if (result.Error != null)
                return StatusCode(500, result.Error.Message);

            var item = new ImageItem
            {
                Url = result.SecureUrl.ToString(),
                UploadedAt = DateTime.UtcNow
            };

            _images.Add(item);

            return Ok(new { success = true, url = item.Url });
        }
       

        //[HttpGet("GetById")]
        //public async Task<IActionResult> GetById(string id)
        //{
        //    var product = await _productService.GetByIdAsync(id);
        //    if (product == null)
        //        return NotFound(new { message = "Product not found." });
        //    return Ok(product);
        //}

        // GET api/product/shop/{shopId}
       
    }
}
