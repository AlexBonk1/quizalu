namespace Quizalu.Server.Abstractions;

public record RoomDto(string Id, Guid HostId, IEnumerable<Guid> Participants);
public interface IRoomManager
{
    Task<IEnumerable<RoomDto>> GetRoomsAsync(CancellationToken cancellationToken = default);
    Task<string> CreateRoomAsync(Guid hostId, CancellationToken cancellationToken = default);
    Task JoinRoomAsync(string roomId, Guid userId, CancellationToken cancellationToken = default);
    Task LeaveRoomAsync(string roomId, Guid userId, CancellationToken cancellationToken = default);
}