using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SesliAsistan.DataAccess.Migrations
{
    /// <summary>
    /// FG-7: İki kullanıcı arasında yönü ne olursa olsun tek arkadaşlık kaydı bulunmasını veritabanı düzeyinde garanti eder.
    /// (RequesterId, AddresseeId) indeksi A→B ve B→A kayıtlarını birlikte engelleyemediği için, aynı anda gönderilen
    /// karşılıklı isteklerde çift kayıt oluşabiliyordu. Bu indeks küçük ve büyük kullanıcı kimliği çifti üzerindedir.
    /// İfade tabanlı indeks EF modelinde tanımlanamadığı için model değişmez; yalnızca SQL ile eklenir.
    /// </summary>
    public partial class Hafta6_FriendshipPairUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Daha önce oluşmuş ters yönlü çift kayıtlardan en eskisi tutulur
            migrationBuilder.Sql(@"
DELETE FROM friendships f
USING friendships g
WHERE LEAST(f.""RequesterId"", f.""AddresseeId"") = LEAST(g.""RequesterId"", g.""AddresseeId"")
  AND GREATEST(f.""RequesterId"", f.""AddresseeId"") = GREATEST(g.""RequesterId"", g.""AddresseeId"")
  AND (f.""CreatedAt"", f.""Id"") > (g.""CreatedAt"", g.""Id"");");

            migrationBuilder.Sql(@"
CREATE UNIQUE INDEX ""IX_friendships_UserPair""
ON friendships (LEAST(""RequesterId"", ""AddresseeId""), GREATEST(""RequesterId"", ""AddresseeId""));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DROP INDEX IF EXISTS ""IX_friendships_UserPair"";");
        }
    }
}
