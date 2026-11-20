namespace Solo_Mate_backend.Repositories;

public class UserRepository : Interfaces.Repositories.IUserRepository
{
    protected Data.AppDbContext DbContext { get; }

    public UserRepository(Data.AppDbContext dbContext)
    {
        DbContext = dbContext;
    }
}
