namespace ClinicManagementSystem.Models
{
    /// <summary>ComboBox entry that carries a database ID behind its display text.</summary>
    public class ComboItem
    {
        public int    Id   { get; }
        public string Text { get; }

        public ComboItem(int id, string text)
        {
            Id   = id;
            Text = text;
        }

        public override string ToString() => Text;
    }
}
