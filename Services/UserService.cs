namespace Solo_Mate_backend.Services;

public class UserService : Interfaces.Services.IUserService
{
    protected Interfaces.Repositories.IUserRepository UserRepository { get; }

    public UserService(Interfaces.Repositories.IUserRepository userRepository)
    {
        UserRepository = userRepository;
    }
}
