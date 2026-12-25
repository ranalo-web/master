using Microsoft.AspNetCore.Mvc;
using Ranalo.Configuration;
using Ranalo.DataStore.DataModels;
using Ranalo.Services;

namespace Ranalo.Controllers
{
    [LoadUserSettingsFromCookie]
    public class CustomerController : Controller
    {
        private readonly IApplicationReportService _applicationReportService;
        private readonly IUserService _userService;
        private readonly ICustomerScreeningService _screening;
        private readonly Ranalo.DataStore.IDeviceLockRepository _deviceLock;
        public CustomerController(IApplicationReportService applicationReportService, IUserService userService, ICustomerScreeningService screening,
            Ranalo.DataStore.IDeviceLockRepository deviceLock)
        {
            _applicationReportService = applicationReportService;
            _userService = userService;
            _screening = screening;
            _deviceLock = deviceLock;
        }

        [Route("order-details/{orderId:int}")]
        public async Task<IActionResult> OrderDetails(long orderId)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }

            await SetViewBags(settings, "customer");

            var customerDetails = await _applicationReportService.GetCustomerDetailsByOrderIdAsync(orderId);

            if(customerDetails == null)
            {
                return View(customerDetails);
            }

            //Get customer Notes
            var notes = await _applicationReportService.GetNotesByOrderIdAsync(orderId);

            if(notes != null)
            {
                foreach (var note in notes)
                {
                    var userDetails = await _userService.GetUserByCustomerIdAsync(note.UserId);
                    if(userDetails.RoleId == UserRole.Dealer)
                    {
                        var dealer = await _userService.GetDealerByUserId(note.UserId);
                        note.UserName = dealer.CompanyName;
                    }
                    else
                    {
                        note.UserName = userDetails.Name;
                    }
                    
                }
                customerDetails.Notes = notes;
            }

            // Screening calls, for approvers and admins on a real order.
            if (customerDetails.OrderID > 0)
            {
                ViewBag.Screening = await _screening.GetOrderScreeningAsync(orderId, customerDetails.DateCreated);

                // Why the deposit checks hold this order (OrderDepositWarnings).
                var code = customerDetails.MpesaDepositRef;
                var paidTo = string.IsNullOrWhiteSpace(code) ? null : await _deviceLock.GetDepositPaidToAsync(code);
                var refused = await _deviceLock.GetRefusedDepositAsync(customerDetails.OrderID);
                ViewBag.DepositWarnings = OrderDepositWarnings.For(customerDetails.OrderID, customerDetails.NationalId, code, paidTo,
                    await _deviceLock.GetRelatedOrdersAsync(customerDetails.OrderID),
                    refused, string.IsNullOrWhiteSpace(refused) ? null : await _deviceLock.GetDepositPaidToAsync(refused),
                    paidTo == null ? null : await _deviceLock.GetOpenContractOnAccountAsync(paidTo),
                    customerDetails.DateCreated,
                    staff: settings.RoleId is UserRole.Admin or UserRole.Approver);
            }

            return View(customerDetails);
        }

        [Route("account-details/{orderId:int}")]
        public async Task<IActionResult> AccountDetails(long orderId)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }

            await SetViewBags(settings, "customer");

            var customerDetails = await _applicationReportService.GetCustomerDetailsByOrderIdAsync(orderId);

            if(customerDetails == null)
            {
                return View(customerDetails);
            }
            //Get customer Notes
            // No order: notes are kept against the account number (the route id).
            var customerId = customerDetails.OrderID == 0 ? orderId : customerDetails.OrderID;
            var notes = await _applicationReportService.GetNotesByOrderIdAsync(customerId);

            if (notes != null)
            {
                foreach (var note in notes)
                {
                    var userDetails = await _userService.GetUserAnyUserByIdAsync(note.UserId);
                    if (userDetails.RoleId == UserRole.Dealer)
                    {
                        var dealer = await _userService.GetDealerByUserId(note.UserId);
                        note.UserName = dealer.CompanyName;
                    }
                    else
                    {
                        note.UserName = userDetails.Name;
                    }

                }
                customerDetails.Notes = notes;
            }

            return View(customerDetails);
        }

        [HttpPost]
        [Route("addcustomernote")]
        public async Task<IActionResult> AddNote(string orderId, string customerNote)
        {
            var settings = HttpContext.Items["UserSettings"] as User;
            if (settings == null)
            {
                return RedirectToAction("Index", "Login");
            }

            await SetViewBags(settings, "approver"); await SetViewBags(settings, "approver");

            await _applicationReportService.AddCustomerNoteAsync(settings.UserId, long.Parse(orderId), customerNote);

            return Redirect($"/account-details/{orderId}");
        }

        private async Task SetViewBags(User settings, string backLink)
        {
            ViewBag.BackLink = backLink;
            ViewBag.IsAdmin = settings.RoleId == UserRole.Admin;
            ViewBag.IsApprover = settings.RoleId == UserRole.Approver;
            ViewBag.IsDealer = settings.RoleId == UserRole.Dealer;
            ViewBag.IsAgent = settings.RoleId == UserRole.Agent;
            ViewBag.UserName = settings.KnownAs;
            if (settings.RoleId == UserRole.Dealer)
            {
                var dealer = await _userService.GetDealerByUserId(settings.UserId);
                ViewBag.UserName = dealer.CompanyName;
            }
        }

    }
}
