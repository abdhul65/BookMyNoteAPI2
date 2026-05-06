using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;
using Org.BouncyCastle.Crypto.Tls;
using System.Net.NetworkInformation;

namespace BookmyNoteAPI.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class UserController : ControllerBase
    {
        private readonly IMongoCollection<Users> _userCollection;
        private readonly IMongoCollection<MobileVendorRegister> _MobileVendorCollection;
        private readonly IMongoCollection<UserRegisteraddress> _userAddress;
        public UserController(IConfiguration configuration)
        {
            var connectionString = configuration["MongoDb:ConnectionString"];
            var databaseName = configuration["MongoDb:DatabaseName"];
            var collectionName = configuration["MongoDb:LoginCollection"];
            var VendorcollectionName = configuration["MongoDb:MobileVendorCollection"];
            var VendorProductscollectionName = configuration["MongoDb:MobileProductVendorCollection"];
            var UserAddressCollection = configuration["MongoDb:UserAddressCollection"];
            

            var client = new MongoClient(connectionString);
            var database = client.GetDatabase(databaseName);

            _userCollection = database.GetCollection<Users>(collectionName);
            _MobileVendorCollection = database.GetCollection<MobileVendorRegister>(VendorcollectionName);
            _userAddress = database.GetCollection<UserRegisteraddress>(UserAddressCollection);

        }

        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody] Users user)
        {
            if (string.IsNullOrEmpty(user.Email) || string.IsNullOrEmpty(user.Password))
                return BadRequest(new { success = false, message = "Email and Password are required" });

            try
            {
                var existing = await _userCollection
                    .Find(u => u.Email == user.Email)
                    .FirstOrDefaultAsync();

                if (existing != null)
                    return Conflict(new { success = false, message = "Email already registered" });
            }
            catch (FormatException ex)
            {
                Console.WriteLine($"Error checking existing user: {ex.Message}");
            }

         

            user.Id = null;
            user.IsActive = true;
            user.CreatedDate = DateTime.UtcNow;

            user.Useraddress.Id = null;

            await _userCollection.InsertOneAsync(user);

            // ✅ Call private method, not the HTTP endpoint
            if (user.Useraddress != null)
            {
                user.Useraddress.Addressid = user.PhoneNumber;
                await SaveUserAddress(user.Useraddress); // ✅ private method
            }

            return Ok(new { success = true, message = "User registered successfully" });
        }

        // ✅ Private method for internal use
        private async Task SaveUserAddress(UserRegisteraddress adrregister)
        {
            adrregister.IsActive = false;
            adrregister.CreatedDate = DateTime.Now;
            await _userAddress.InsertOneAsync(adrregister);
        }

        // ✅ Public endpoint for direct API calls
        [HttpPost("RegisterUserAddress")]
        public async Task<IActionResult> RegisterUserAddress(UserRegisteraddress adrregister)
        {
            await SaveUserAddress(adrregister);
            return Ok(new { success = true, message = "Address inserted successfully" });
        }
        // ✅ LOGIN (simple check)
        [HttpGet("Login")]
        public async Task<IActionResult> Login([FromQuery] Login LGN)
        {



            var user = await _userCollection
                .Find(u => u.Email == LGN.Email && u.IsActive && u.Password.ToString()==LGN.Password.ToString())
                .FirstOrDefaultAsync();
           
            if (user == null)
                return NotFound("User not found");

            return Ok(user);
        }

        // ✅ LIST USERS
        [HttpGet("ListUsers")]
        public async Task<IActionResult> ListUsers()
        {
            var users = await _userCollection.Find(_ => true).ToListAsync();
            return Ok(users);
        }

        // ✅ UPDATE (Deactivate user)
        [HttpPost("InactiveUser")]
        public async Task<IActionResult> InactiveUser(string id,bool status)
        {
            var update = Builders<Users>.Update.Set(x => x.IsActive, status);

            var result = await _userCollection.UpdateOneAsync(
                x => x.Email == id,
                update
            );

            if (result.ModifiedCount == 0)
                return NotFound("User not found");

            return Ok("User deactivated");
        }

        // ✅ UPDATE (Deactivate user)
        [HttpPost("EditUser")]
        public async Task<IActionResult> EditUser([FromBody] Users usr)
        {
            var update = Builders<Users>.Update
             .Set(x => x.Name, usr.Name)
             .Set(x => x.Email, usr.Email);
            

            var result = await _userCollection.UpdateOneAsync(
                x => x.Email == usr.Email,  // ← filter by email (single condition)
                update
            );
           

            return Ok("User edited");

        }

        [HttpGet("SingleUser")]
        public async Task<IActionResult> SingleUser(string Email)
        {
            var users = await _userCollection.Find(x => x.Email == Email).ToListAsync();
            return Ok(users);

        }

        [HttpGet("MobileLogin")]
        public async Task<IActionResult> MobileLogin(string emailId, string password,int checktype)
        {
             var user = new MobileVendorRegister();
            if (checktype==1)
            {
                 user = await _MobileVendorCollection
               .Find(x => x.EmailId == emailId && x.IsActive && x.Password == password)
               .FirstOrDefaultAsync();
                if (user == null)
                    return NotFound("User not found");

            }
            else if(checktype==2)
            {
                 user = await _MobileVendorCollection
               .Find(x => x.EmailId == emailId)
               .FirstOrDefaultAsync();
                
               
            }

            return Ok(user);

        }

        [HttpPost("MobileVendorRegister")]
        public async Task<IActionResult> MobileVendorRegister(MobileVendorRegister vdnregister)
        {
            vdnregister.IsActive = false;
            vdnregister.LisenceNo = 0;

            await _MobileVendorCollection.InsertOneAsync(vdnregister);

            return Ok("User inserted successfully");
        }

     


    }
}