
using API.Controllers;
using API.CustomExceptions;
using API.Dtos;
using API.Models;
using API.Profiles;
using APITests.Fakes;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace APITests.Controllers
{
    public class LoansControllerTests
    {
        private readonly IMapper _mapper;

        // xUnit luo testiluokasta uuden instanssin jokaista testiä varten,
        // joten konstruktori toimii testien yhteisenä alustuksena
        public LoansControllerTests()
        {
            // Mapper konfataan samalla tavalla kuin Program.cs:ssä
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAutoMapper(cfg => { }, typeof(LoanProfile));

            _mapper = services.BuildServiceProvider().GetRequiredService<IMapper>();
        }

        [Fact]
        public async Task Borrow_OnNotFound_Returns404()
        {
            var controller = new LoansController(new FakeLoanService(null, new NotFoundException()), _mapper);
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };
            controller.HttpContext.Items["currentUser"] = new AppUser
            {
                Id = 1,
                UserName = "matti",
                Role = "user",
                HashedPassword = "x"
            };

            var result = await controller.Borrow(new BorrowReq { ItemCopyId = 1 });

            // Assert
            var notfound = Assert.IsType<NotFoundObjectResult>(result.Result);
            Assert.Equal(404, notfound.StatusCode);
        }




        [Fact]
        public async Task Borrow_OnSuccess_Returns200()
        {
            // Arrange
            var loan = new Loan { Id = 1, ItemCopyId = 1, AppUserId = 1 };
            var controller = new LoansController(new FakeLoanService(loan), _mapper);

            // Simuloidaan middlewaren asettama käyttäjä
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };
            controller.HttpContext.Items["currentUser"] = new AppUser
            {
                Id = 1,
                UserName = "matti",
                Role = "user",
                HashedPassword = "x"
            };

            // Act
            var result = await controller.Borrow(new BorrowReq { ItemCopyId = 1 });

            // Assert
            var ok = Assert.IsType<OkObjectResult>(result.Result);
            Assert.Equal(200, ok.StatusCode);
        }
    }
}