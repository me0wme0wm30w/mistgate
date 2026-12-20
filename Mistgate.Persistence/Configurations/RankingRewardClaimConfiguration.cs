using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Ranking;

namespace Mistgate.Persistence.Configurations;

public sealed class RankingRewardClaimConfiguration : IEntityTypeConfiguration<RankingRewardClaim>
{
    public void Configure(EntityTypeBuilder<RankingRewardClaim> builder)
    {
        builder.ToTable("ranking_reward_claims");
        builder.HasKey(r => new { r.CharacterId, r.RankingType, r.Day });
    }
}
