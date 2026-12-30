// Aurora.Forms has no version for net8.0
#if !NET8_0
using System.Windows.Forms;
using Aurora.Forms.CustomControls.RegExpTextBox;
using AuroraDataGrid = Aurora.Forms.CustomDataGrid.DataGrid;

namespace AuroraUnitTests;

[Apartment(ApartmentState.STA)]
public class AuroraForms
{
    [Test]
    public void EmailTextBoxAcceptsAddress()
    {
        using EmailTextBox box = new EmailTextBox();
        // the same pattern works in the base class
        using RegExpTextBox reference = new RegExpTextBox { RegExpPattern = box.RegExpPattern };
        reference.Text = "anna@example.com";
        Assert.That(reference.IsValid, Is.True, "precondition: the pattern matches");

        box.Text = "anna@example.com";

        Assert.That(box.IsValid, Is.True);
    }

    /// <summary>
    /// the check runs with every key, a long text without @ must not block the user interface
    /// </summary>
    [Test]
    public void EmailTextBoxRejectsLongTextQuickly()
    {
        using EmailTextBox box = new EmailTextBox();
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        box.Text = new string('a', 5000);
        Assert.That(box.IsValid, Is.False);
        Assert.That(watch.ElapsedMilliseconds, Is.LessThan(1000));
    }

    [TestCase("a.b-c_d@mail.example.co.at", true)]
    [TestCase("a@b", false)]
    [TestCase("a..b@example.com", false)]
    [TestCase("@example.com", false)]
    public void EmailTextBoxChecksAddress(string text, bool valid)
    {
        using EmailTextBox box = new EmailTextBox { Text = text };
        Assert.That(box.IsValid, Is.EqualTo(valid));
    }

    [Test]
    public void NumericColumnIsReadOnly()
    {
        using DataGridViewColumn column = AuroraDataGrid.CreateNumericColumn("Size", "Size", true);
        Assert.That(column.ReadOnly, Is.True);
    }

    [Test]
    public void CheckBoxColumnIsReadOnly()
    {
        using DataGridViewColumn column = AuroraDataGrid.CreateCheckBoxColumn("Active", "Active", true);
        Assert.That(column.ReadOnly, Is.True);
    }
}
#endif
