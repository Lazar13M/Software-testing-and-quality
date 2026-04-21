using Microsoft.AspNetCore.Mvc;
using LibraryManagement.Server.Models;
using LibraryManagement.Server.Services;

namespace LibraryManagement.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MembersController : ControllerBase
{
    private readonly IMemberService _memberService;

    public MembersController(IMemberService memberService)
    {
        _memberService = memberService;
    }

    [HttpGet]
    public async Task<ActionResult<List<Member>>> GetAll()
    {
        return await _memberService.GetAllMembers();
    }

    [HttpPost]
    public async Task<ActionResult<Member>> Create(Member member)
    {
        try
        {
            var created = await _memberService.AddMember(member);
            return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
