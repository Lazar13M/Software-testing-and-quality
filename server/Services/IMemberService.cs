using LibraryManagement.Server.Models;

namespace LibraryManagement.Server.Services;

public interface IMemberService
{
    Task<Member> AddMember(Member member);
    Task<List<Member>> GetAllMembers();
    Task<Member?> GetMemberById(int id);
}
