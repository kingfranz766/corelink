using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Threading.Tasks;

namespace CoreLink.Middleware
{
    public class RoleBasedRedirectMiddleware
    {
        private readonly RequestDelegate _next;

        public RoleBasedRedirectMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var path = context.Request.Path.Value?.ToLower();

            // Skip middleware for login, register, and static files
            if (path == null ||
                path.StartsWith("/login") ||
                path.StartsWith("/register") ||
                path.StartsWith("/_") ||
                path.StartsWith("/css") ||
                path.StartsWith("/js") ||
                path.StartsWith("/img") ||
                path.StartsWith("/lib"))
            {
                await _next(context);
                return;
            }

            // Check login status and role
            var isLoggedIn = context.Session.GetString("IsLoggedIn") == "true";
            var userRole = context.Session.GetString("UserRole");

            if (!isLoggedIn)
            {
                // Redirect to login if accessing protected routes
                if (IsProtectedRoute(path))
                {
                    context.Response.Redirect("/login");
                    return;
                }
            }
            else
            {
                // Role-based restrictions
                if (userRole == "Cashier")
                {
                    // Cashiers cannot access admin routes
                    if (IsAdminRoute(path))
                    {
                        context.Response.Redirect("/pos");
                        return;
                    }
                }
                else if (userRole == "Admin" || userRole == "SuperAdmin")
                {
                    // Admins cannot access POS/InventoryClerk routes
                    if (path.StartsWith("/pos"))
                    {
                        context.Response.Redirect("/home");
                        return;
                    }
                    else if(path.StartsWith("/inventorymanagement"))
                    {
                        context.Response.Redirect("/home");
                        return;
                    }

                    // Optional: redirect admins from root "/" to dashboard
                    if (path == "/")
                    {
                        context.Response.Redirect("/home");
                        return;
                    }

                }
                else if (userRole == "Inventory Clerk")
                {
                    var allowedRoutes = new[]
                    {
                        "/inventorymanagement"
                    };

                    bool isAllowed = allowedRoutes.Any(route => path.StartsWith(route));

                    if (!isAllowed)
                    {
                        context.Response.Redirect("/inventorymanagement");
                        return;
                    }
                }

            }

            await _next(context);
        }

        private bool IsAdminRoute(string path)
        {
            var adminRoutes = new[]
            {
                "/home",
                "/sales",
                "/inventory",
                "/suppliers",
                "/finance",
                "/reports",
                "/cashier",
                "/audit",
                "/inventoryclerk"
            };

            return adminRoutes.Any(route => path.StartsWith(route));
        }

        private bool IsProtectedRoute(string path)
        {
            var protectedRoutes = new[]
            {
                "/home",
                "/sales",
                "/inventory",
                "/suppliers",
                "/finance",
                "/reports",
                "/pos",
                "/cashier",
                "/inventorymanagement",
                "/profile",
                "/profile/change-password",
                "/audit"
            };

            return protectedRoutes.Any(route => path.StartsWith(route));
        }
    }
}
