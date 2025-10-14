using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using UnicornStore.Models;
using UnicornStore.ViewModels;

namespace UnicornStore.Areas.Admin.Controllers
{
    public class UnicornStoreContext
    {
        public UnicornStoreContext()
        {
            Blessings = new BlessingSet();
            Genres = new List<Genre>();
            Unicorns = new List<Unicorn>();
        }

        public BlessingSet Blessings { get; set; }
        public List<Genre> Genres { get; set; }
        public List<Unicorn> Unicorns { get; set; }
    }

    public class BlessingSet : List<Blessing>
    {
        public BlessingSet Include(Func<Blessing, object> selector)
        {
            return this;
        }

        public BlessingSet Where(Func<Blessing, bool> predicate)
        {
            var result = new BlessingSet();
            result.AddRange(this.Where(predicate));
            return result;
        }

        public async Task<List<Blessing>> ToListAsync()
        {
            return await Task.FromResult(this.ToList());
        }

        public async Task<Blessing> FirstOrDefaultAsync()
        {
            return await Task.FromResult(this.FirstOrDefault());
        }

        public void Update(Blessing blessing)
        {
            var existing = this.FirstOrDefault(b => b.BlessingId == blessing.BlessingId);
            if (existing != null)
            {
                var index = this.IndexOf(existing);
                this[index] = blessing;
            }
        }
    }

    public static class UnicornStoreContextExtensions
    {
        public static async Task<int> SaveChangesAsync(this UnicornStoreContext context, CancellationToken cancellationToken = default)
        {
            return await Task.FromResult(0);
        }

        public static async Task<int> SaveChangesAsync(this UnicornStoreContext context)
        {
            return await Task.FromResult(0);
        }
    }
    [Area("Admin")]
    [Authorize("ManageStore")]
    public class StoreManagerController : Controller
    {
        private readonly AppSettings _appSettings;

        public StoreManagerController(UnicornStoreContext dbContext, IOptions<AppSettings> options)
        {
            DbContext = dbContext;
            _appSettings = options.Value;
        }

        public UnicornStoreContext DbContext { get; }

        //
        // GET: /StoreManager/
        public async Task<IActionResult> Index()
        {
            var blessings = await DbContext.Blessings
                .Include(a => a.Genre)
                .Include(a => a.Unicorn)
                .ToListAsync();

            return View(blessings);
        }

        //
        // GET: /StoreManager/Details/5
        public async Task<IActionResult> Details(
            [FromServices] IMemoryCache cache,
            int id)
        {
            var cacheKey = GetCacheKey(id);

            Blessing blessing;
            if (!cache.TryGetValue(cacheKey, out blessing))
            {
                blessing = await DbContext.Blessings
                        .Where(a => a.BlessingId == id)
                        .Include(a => a.Unicorn)
                        .Include(a => a.Genre)
                        .FirstOrDefaultAsync();

                if (blessing != null)
                {
                    if (_appSettings.CacheDbResults)
                    {
                        //Remove it from cache if not retrieved in last 10 minutes.
                        cache.Set(
                            cacheKey,
                            blessing,
                            new MemoryCacheEntryOptions().SetSlidingExpiration(TimeSpan.FromMinutes(10)));
                    }
                }
            }

            if (blessing == null)
            {
                cache.Remove(cacheKey);
                return NotFound();
            }

            return View(blessing);
        }

        //
        // GET: /StoreManager/Create
        public IActionResult Create()
        {
            ViewBag.GenreId = new SelectList(new List<object>(), "GenreId", "Name");
            ViewBag.UnicornId = new SelectList(new List<object>(), "UnicornId", "Name");
            return View();
        }

        // POST: /StoreManager/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Blessing blessing,
            [FromServices] IMemoryCache cache,
            CancellationToken requestAborted)
        {
            if (ModelState.IsValid)
            {
                DbContext.Blessings.Add(blessing);
                await DbContext.SaveChangesAsync(requestAborted);

                var blessingData = new BlessingData
                {
                    Title = blessing.Title,
                    Url = Url.Action("Details", "Store", new { id = blessing.BlessingId })
                };

                cache.Remove("latestBlessing");
                return RedirectToAction("Index");
            }

            ViewBag.GenreId = new SelectList(new List<object>(), "GenreId", "Name", blessing.GenreId);
            ViewBag.UnicornId = new SelectList(new List<object>(), "UnicornId", "Name", blessing.UnicornId);
            return View(blessing);
        }

        //
        // GET: /StoreManager/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var blessing = DbContext.Blessings.
                Where(a => a.BlessingId == id).
                FirstOrDefault();

            if (blessing == null)
            {
                return NotFound();
            }

            ViewBag.GenreId = new SelectList(new List<object>(), "GenreId", "Name", blessing.GenreId);
            ViewBag.UnicornId = new SelectList(new List<object>(), "UnicornId", "Name", blessing.UnicornId);
            return View(blessing);
        }

        //
        // POST: /StoreManager/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            [FromServices] IMemoryCache cache,
            Blessing blessing,
            CancellationToken requestAborted)
        {
            if (ModelState.IsValid)
            {
                DbContext.Blessings.Update(blessing);
                await DbContext.SaveChangesAsync(requestAborted);
                //Invalidate the cache entry as it is modified
                cache.Remove(GetCacheKey(blessing.BlessingId));
                return RedirectToAction("Index");
            }

            ViewBag.GenreId = new SelectList(new List<object>(), "GenreId", "Name", blessing.GenreId);
            ViewBag.UnicornId = new SelectList(new List<object>(), "UnicornId", "Name", blessing.UnicornId);
            return View(blessing);
        }

        //
        // GET: /StoreManager/RemoveBlessing/5
        public async Task<IActionResult> RemoveBlessing(int id)
        {
            var blessing = DbContext.Blessings.Where(a => a.BlessingId == id).FirstOrDefault();
            if (blessing == null)
            {
                return NotFound();
            }

            return View(blessing);
        }

        //
        // POST: /StoreManager/RemoveBlessing/5
        [HttpPost, ActionName("RemoveBlessing")]
        public async Task<IActionResult> RemoveBlessingConfirmed(
            [FromServices] IMemoryCache cache,
            int id,
            CancellationToken requestAborted)
        {
            var blessing = DbContext.Blessings.Where(a => a.BlessingId == id).FirstOrDefault();
            if (blessing == null)
            {
                return NotFound();
            }

            DbContext.Blessings.Remove(blessing);
            await DbContext.SaveChangesAsync(requestAborted);
            //Remove the cache entry as it is removed
            cache.Remove(GetCacheKey(id));

            return RedirectToAction("Index");
        }

        private static string GetCacheKey(int id)
        {
            return string.Format("blessing_{0}", id);
        }

        // NOTE: this is used for end to end testing only
        //
        // GET: /StoreManager/GetBlessingIdFromName
        // Note: Added for automated testing purpose. Application does not use this.
        [HttpGet]
        [SkipStatusCodePages]
        [EnableCors("CorsPolicy")]
        public async Task<IActionResult> GetBlessingIdFromName(string blessingName)
        {
            var blessing = DbContext.Blessings.Where(a => a.Title == blessingName).FirstOrDefault();

            if (blessing == null)
            {
                return NotFound();
            }

            return Content(blessing.BlessingId.ToString());
        }
    }
}
