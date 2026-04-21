using Microsoft.EntityFrameworkCore;
using LibraryManagement.Server.Data;
using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public class MemberService : IMemberService
{
    private readonly LibraryDbContext _context;

    public MemberService(LibraryDbContext context)
    {
        _context = context;
    }

    public async Task<Member> AddMember(Member member)
    {
        if (string.IsNullOrWhiteSpace(member.FullName))
            throw new ArgumentException("FullName cannot be empty.");

        if (string.IsNullOrWhiteSpace(member.Email))
            throw new ArgumentException("Email cannot be empty.");

        var emailExists = await _context.Members.AnyAsync(m => m.Email == member.Email);
        if (emailExists)
            throw new ArgumentException("A member with this email already exists.");

        member.MembershipDate = DateTime.UtcNow;

        _context.Members.Add(member);
        await _context.SaveChangesAsync();
        return member;
    }

    public async Task<List<Member>> GetAllMembers()
    {
        return await _context.Members.ToListAsync();
    }

    public async Task<Member?> GetMemberById(int id)
    {
        return await _context.Members.FindAsync(id);
    }
}
