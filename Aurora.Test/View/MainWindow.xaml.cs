using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Aurora.Test.Model;
using Aurora.Wpf.Behaviors.WindowState;
#if NET48
using System.Windows.Interactivity;
#else
using Microsoft.Xaml.Behaviors;
#endif

namespace Aurora.Test.View
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            // added in code, the xaml namespace of the behaviors differs between .NET Framework and .NET
            ManagePositions positions = new ManagePositions { Context = "Aurora.Test" };
            Interaction.GetBehaviors(this).Add(positions);
            BindingOperations.SetBinding(positions, ManagePositions.ActivatedProperty,
                new Binding(nameof(MainViewViM.StoreWindowState)) { Source = DataContext, Mode = BindingMode.TwoWay });
        }
    }
}
