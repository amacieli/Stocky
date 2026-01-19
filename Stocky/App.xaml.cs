using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Configuration;
using System.Data;
using System.Windows;

namespace Stocky
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static IConfiguration Configuration { get; private set; }
        protected override void OnStartup(StartupEventArgs e) 
        { 
            base.OnStartup(e); 
            
            using var db = new AppDbContext(); 
            db.Database.Migrate();
        }
    }
}
