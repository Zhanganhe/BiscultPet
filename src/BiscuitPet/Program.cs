using System.Windows.Forms;
using BiscuitPet.Desktop;

namespace BiscuitPet;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var instanceGate = new SingleInstanceGate(@"Local\BiscuitPet");
        if (!instanceGate.IsOwner)
        {
            return;
        }

        Application.Run(new PetForm());
    }
}
