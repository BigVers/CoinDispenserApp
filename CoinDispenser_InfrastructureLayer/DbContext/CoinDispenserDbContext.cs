using CoinDispenser_InfrastructureLayer.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoinDispenser_InfrastructureLayer.DbContext
{
     public class CoinDispenserDbContext : IdentityDbContext
    {
        public CoinDispenserDbContext(DbContextOptions<CoinDispenserDbContext> options) : base(options) { }


        public DbSet<Transactions> Transactions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
        }
    }
}
