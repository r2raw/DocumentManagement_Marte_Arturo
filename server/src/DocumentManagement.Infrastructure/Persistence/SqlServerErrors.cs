
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;


namespace DocumentManagement.Infrastructure.Persistence
{

    internal static class SqlServerErrors
    {
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;

        public static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
            ex.InnerException is SqlException sqlEx
            && (sqlEx.Number == UniqueIndexViolation || sqlEx.Number == UniqueConstraintViolation);
    }

}
