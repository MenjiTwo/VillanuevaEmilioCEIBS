using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InventoryMvcApp.Data;
using InventoryMvcApp.Models;

namespace InventoryMvcApp.Controllers;

public class BorrowRecordsController : Controller
{
    private readonly AppDbContext _context;

    public BorrowRecordsController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var records = await _context.BorrowRecords
            .Include(b => b.Borrower)
            .Include(b => b.Equipment)
                .ThenInclude(e => e!.Category)
            .OrderByDescending(b => b.Id)
            .ToListAsync();
        return View(records);
    }

    public async Task<IActionResult> Create()
    {
        await PopulateDropdowns();
        return View(new BorrowRecord());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BorrowRecord borrowRecord)
    {
        var equipment = await _context.Equipments.FindAsync(borrowRecord.EquipmentId);

        if (equipment == null)
        {
            ModelState.AddModelError(string.Empty, "Selected equipment was not found.");
        }
        else if (!equipment.IsOperational)
        {
            ModelState.AddModelError(string.Empty,
                "Cannot borrow this equipment because it is currently under repair.");
        }
        else if (equipment.AvailableStock < borrowRecord.Quantity)
        {
            ModelState.AddModelError(string.Empty,
                $"Insufficient stock. Only {equipment.AvailableStock} unit(s) available for borrowing.");
        }

        if (ModelState.IsValid && equipment != null)
        {
            equipment.AvailableStock -= borrowRecord.Quantity;
            borrowRecord.IsReturned = false;
            _context.BorrowRecords.Add(borrowRecord);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        await PopulateDropdowns(borrowRecord.BorrowerId, borrowRecord.EquipmentId);
        return View(borrowRecord);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var record = await _context.BorrowRecords
            .Include(b => b.Equipment)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (record == null) return NotFound();

        if (!record.IsReturned)
        {
            record.IsReturned = true;
            if (record.Equipment != null)
            {
                record.Equipment.AvailableStock += record.Quantity;
            }
            await _context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.BorrowRecords
            .Include(b => b.Borrower)
            .Include(b => b.Equipment)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (record == null) return NotFound();

        return View(record);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.BorrowRecords
            .Include(b => b.Equipment)
            .FirstOrDefaultAsync(b => b.Id == id);
        if (record == null) return NotFound();

        if (!record.IsReturned && record.Equipment != null)
        {
            record.Equipment.AvailableStock += record.Quantity;
        }

        _context.BorrowRecords.Remove(record);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateDropdowns(int? borrowerId = null, int? equipmentId = null)
    {
        var borrowers = await _context.Borrowers.ToListAsync();
        var equipments = await _context.Equipments.ToListAsync();

        ViewBag.Borrowers = new SelectList(
            borrowers.Select(b => new { b.Id, Label = $"{b.FullName} ({b.IdNumber})" }),
            "Id", "Label", borrowerId);

        ViewBag.Equipments = new SelectList(
            equipments.Select(e => new
            {
                e.Id,
                Label = $"{e.AssetTag} - {e.ItemName} (Stock: {e.AvailableStock}, {(e.IsOperational ? "Operational" : "Under Repair")})"
            }),
            "Id", "Label", equipmentId);
    }
}
