using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Ranking;

namespace Mistgate.Persistence.Configurations;

public sealed class HallOfHeroVoteConfiguration : IEntityTypeConfiguration<HallOfHeroVote>
{
    public void Configure(EntityTypeBuilder<HallOfHeroVote> builder)
    {
        builder.ToTable("hall_of_hero_votes");
        builder.HasKey(v => v.Id);

        builder.HasIndex(v => new { v.VoterId, v.Day });
        builder.HasIndex(v => v.TargetId);
    }
}
