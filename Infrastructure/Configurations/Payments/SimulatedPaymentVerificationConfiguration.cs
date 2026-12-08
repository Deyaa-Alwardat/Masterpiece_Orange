using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Configurations.Payments;

public sealed class SimulatedPaymentVerificationConfiguration : IEntityTypeConfiguration<SimulatedPaymentVerification>
{
    public void Configure(EntityTypeBuilder<SimulatedPaymentVerification> e)
    {
        e.ToTable("simulated_payment_verifications", t =>
        {
            t.HasCheckConstraint("CK_demo_verify_attempts", "[attempts] BETWEEN 0 AND 5 AND [resends] BETWEEN 0 AND 2");
            t.HasCheckConstraint("CK_demo_verify_status", "[status] IN ('active','details','consumed','locked')");
            t.HasCheckConstraint("CK_demo_verify_outcome", "[outcome] IN ('succeeded','failed')");
        });
        e.HasKey(x => x.PaymentId);
        e.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedNever();
        e.HasOne<SimulatedPayment>().WithOne().HasForeignKey<SimulatedPaymentVerification>(x => x.PaymentId).OnDelete(DeleteBehavior.Cascade);
        e.Property(x => x.RequestId).HasColumnName("request_id"); e.Property(x => x.Nonce).HasColumnName("nonce");
        e.Property(x => x.CodeHash).HasColumnName("code_hash").HasMaxLength(32);
        e.Property(x => x.ProtectedDemoCode).HasColumnName("protected_demo_code").HasMaxLength(2000);
        e.Property(x => x.MaskedAccount).HasColumnName("masked_account").HasMaxLength(60);
        e.Property(x => x.Outcome).HasColumnName("outcome").HasMaxLength(12);
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(12);
        e.Property(x => x.Attempts).HasColumnName("attempts"); e.Property(x => x.Resends).HasColumnName("resends");
        e.Property(x => x.ExpiresAt).HasColumnName("expires_at"); e.Property(x => x.NextSendAt).HasColumnName("next_send_at");
        e.Property(x => x.VerifiedAt).HasColumnName("verified_at"); e.Property(x => x.RowVersion).HasColumnName("row_version").IsRowVersion();
    }
}
