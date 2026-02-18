using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace indexados
{
    public partial class Form1 : Form
    {
        const int NameChars = 30; // fixed chars for name
        // record size in bytes: Id (4) + NameChars * 2 (Unicode) + Age (4) + Deleted (1)
        readonly int RecordSize = 4 + NameChars * 2 + 4 + 1;

        string dataFile = "datos.dat";
        string indexFile = "indice.idx";

        // index: id -> record number (0-based)
        Dictionary<int, int> index = new Dictionary<int, int>();

        public Form1()
        {
            InitializeComponent();

            // wire events
            btnCargar.Click += BtnCargar_Click;
            btnGuardar.Click += BtnGuardar_Click;
            btnModificar.Click += BtnModificar_Click;
            btnEliminar.Click += BtnEliminar_Click;
            btnBuscar.Click += BtnBuscar_Click;
            btnGuardarArchivo.Click += BtnGuardarArchivo_Click;

            // ensure files exist
            if (!File.Exists(dataFile)) File.Create(dataFile).Dispose();
            LoadIndex();
            LoadAll();
        }

        void ClearInputs()
        {
            txtId.Text = string.Empty;
            txtNombre.Text = string.Empty;
            txtEdad.Text = string.Empty;
            txtBuscar.Text = string.Empty;
        }

        class Record
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int Age { get; set; }
            public bool Deleted { get; set; }
        }

        void LoadIndex()
        {
            index.Clear();
            if (File.Exists(indexFile))
            {
                foreach (var line in File.ReadAllLines(indexFile))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split(',');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int id) && int.TryParse(parts[1], out int rec))
                    {
                        index[id] = rec;
                    }
                }
            }
            else
            {
                // rebuild index from data file
                RebuildIndexFromData();
            }
        }

        void SaveIndex()
        {
            var lines = index.Select(kv => kv.Key + "," + kv.Value).ToArray();
            File.WriteAllLines(indexFile, lines, Encoding.UTF8);
        }

        void RebuildIndexFromData()
        {
            index.Clear();
            using (var fs = new FileStream(dataFile, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs, Encoding.Unicode))
            {
                int recNum = 0;
                while (fs.Position + RecordSize <= fs.Length)
                {
                    int id = br.ReadInt32();
                    // read fixed name
                    var nameChars = new char[NameChars];
                    for (int i = 0; i < NameChars; i++) nameChars[i] = br.ReadChar();
                    string name = new string(nameChars).TrimEnd('\0');
                    int age = br.ReadInt32();
                    bool deleted = br.ReadBoolean();

                    if (!deleted)
                    {
                        if (!index.ContainsKey(id)) index[id] = recNum;
                    }
                    recNum++;
                }
            }
            SaveIndex();
        }

        Record ReadRecordAt(int recNum)
        {
            using (var fs = new FileStream(dataFile, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs, Encoding.Unicode))
            {
                long offset = (long)recNum * RecordSize;
                if (offset + RecordSize > fs.Length) return null;
                fs.Seek(offset, SeekOrigin.Begin);
                int id = br.ReadInt32();
                var nameChars = new char[NameChars];
                for (int i = 0; i < NameChars; i++) nameChars[i] = br.ReadChar();
                string name = new string(nameChars).TrimEnd('\0');
                int age = br.ReadInt32();
                bool deleted = br.ReadBoolean();
                return new Record { Id = id, Name = name, Age = age, Deleted = deleted };
            }
        }

        void WriteRecordAt(int recNum, Record r)
        {
            using (var fs = new FileStream(dataFile, FileMode.OpenOrCreate, FileAccess.Write))
            using (var bw = new BinaryWriter(fs, Encoding.Unicode))
            {
                long offset = (long)recNum * RecordSize;
                fs.Seek(offset, SeekOrigin.Begin);
                bw.Write(r.Id);
                var padded = (r.Name ?? string.Empty).PadRight(NameChars, '\0');
                for (int i = 0; i < NameChars; i++) bw.Write(padded[i]);
                bw.Write(r.Age);
                bw.Write(r.Deleted);
            }
        }

        int AppendRecord(Record r)
        {
            int recNum;
            using (var fs = new FileStream(dataFile, FileMode.OpenOrCreate, FileAccess.Write))
            using (var bw = new BinaryWriter(fs, Encoding.Unicode))
            {
                recNum = (int)(fs.Length / RecordSize);
                fs.Seek(0, SeekOrigin.End);
                bw.Write(r.Id);
                var padded = (r.Name ?? string.Empty).PadRight(NameChars, '\0');
                for (int i = 0; i < NameChars; i++) bw.Write(padded[i]);
                bw.Write(r.Age);
                bw.Write(r.Deleted);
            }
            return recNum;
        }

        void LoadAll()
        {
            // prepare grid
            dataGridView1.Rows.Clear();
            dataGridView1.Columns.Clear();
            dataGridView1.Columns.Add("Id", "Id");
            dataGridView1.Columns.Add("Name", "Nombre");
            dataGridView1.Columns.Add("Age", "Edad");

            if (!File.Exists(dataFile)) return;
            long totalRecs = new FileInfo(dataFile).Length / RecordSize;
            for (int i = 0; i < totalRecs; i++)
            {
                var r = ReadRecordAt(i);
                if (r != null && !r.Deleted)
                {
                    dataGridView1.Rows.Add(r.Id, r.Name, r.Age);
                }
            }
        }

        // button handlers
        private void BtnCargar_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Abrir archivo de datos";
                ofd.Filter = "Datos (*.dat;*.idx)|*.dat;*.idx|Todos los archivos (*.*)|*.*";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        var selected = ofd.FileName;
                        var ext = Path.GetExtension(selected)?.ToLowerInvariant();
                        if (ext == ".idx")
                        {
                            indexFile = selected;
                            dataFile = Path.ChangeExtension(indexFile, ".dat");
                        }
                        else
                        {
                            dataFile = selected;
                            indexFile = Path.ChangeExtension(dataFile, ".idx");
                        }

                        // ensure data file exists
                        if (!File.Exists(dataFile)) File.Create(dataFile).Dispose();

                        // if index doesn't exist, rebuild; otherwise load
                        if (!File.Exists(indexFile)) RebuildIndexFromData();
                        else LoadIndex();

                        LoadAll();
                        ClearInputs();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error al cargar archivo: " + ex.Message);
                    }
                }
            }
        }

        private void BtnGuardar_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtId.Text, out int id)) { MessageBox.Show("Id inválido"); return; }
            if (string.IsNullOrWhiteSpace(txtNombre.Text)) { MessageBox.Show("Nombre requerido"); return; }
            if (!int.TryParse(txtEdad.Text, out int age)) { MessageBox.Show("Edad inválida"); return; }

            // check both index and file for existing id
            if (index.ContainsKey(id) || FindRecordNumberById(id) >= 0) { MessageBox.Show("Id ya existe"); return; }

            var r = new Record { Id = id, Name = txtNombre.Text.Trim(), Age = age, Deleted = false };
            int recNum = AppendRecord(r);
            index[id] = recNum;
            SaveIndex();
            LoadAll();
            ClearInputs();
        }

        private void BtnModificar_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtId.Text, out int id)) { MessageBox.Show("Id inválido"); return; }
            if (!index.TryGetValue(id, out int recNum)) { MessageBox.Show("Id no encontrado"); return; }
            if (!int.TryParse(txtEdad.Text, out int age)) { MessageBox.Show("Edad inválida"); return; }
            var r = new Record { Id = id, Name = txtNombre.Text.Trim(), Age = age, Deleted = false };
            WriteRecordAt(recNum, r);
            LoadAll();
            ClearInputs();
        }

        private void BtnEliminar_Click(object sender, EventArgs e)
        {
            try
            {
                int id;
                // try from txtId, otherwise from selected row
                if (!int.TryParse(txtId.Text, out id))
                {
                    if (dataGridView1.SelectedRows.Count > 0)
                    {
                        var cell = dataGridView1.SelectedRows[0].Cells[0].Value;
                        if (cell == null || !int.TryParse(cell.ToString(), out id))
                        {
                            MessageBox.Show("Id inválido");
                            return;
                        }
                    }
                    else
                    {
                        MessageBox.Show("Id inválido");
                        return;
                    }
                }

                int recNum;
                if (!index.TryGetValue(id, out recNum))
                {
                    // try to find in file if index out of date
                    recNum = FindRecordNumberById(id);
                    if (recNum < 0)
                    {
                        MessageBox.Show("Id no encontrado");
                        return;
                    }
                }

                var r = ReadRecordAt(recNum);
                if (r == null) { MessageBox.Show("Registro no válido"); return; }
                if (r.Deleted) { MessageBox.Show("Registro ya eliminado"); return; }
                r.Deleted = true;
                WriteRecordAt(recNum, r);
                if (index.ContainsKey(id)) index.Remove(id);
                SaveIndex();
                LoadAll();
                ClearInputs();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al eliminar: " + ex.Message);
            }
        }

        int FindRecordNumberById(int id)
        {
            if (!File.Exists(dataFile)) return -1;
            using (var fs = new FileStream(dataFile, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs, Encoding.Unicode))
            {
                int recNum = 0;
                while (fs.Position + RecordSize <= fs.Length)
                {
                    int curId = br.ReadInt32();
                    // skip name
                    for (int i = 0; i < NameChars; i++) br.ReadChar();
                    int age = br.ReadInt32();
                    bool deleted = br.ReadBoolean();
                    if (curId == id && !deleted) return recNum;
                    recNum++;
                }
            }
            return -1;
        }

        private void BtnBuscar_Click(object sender, EventArgs e)
        {
            if (!int.TryParse(txtBuscar.Text, out int id)) { MessageBox.Show("Id inválido"); return; }
            if (!index.TryGetValue(id, out int recNum)) { MessageBox.Show("Id no encontrado"); return; }
            var r = ReadRecordAt(recNum);
            if (r == null || r.Deleted) { MessageBox.Show("Registro no encontrado"); return; }
            txtId.Text = r.Id.ToString();
            txtNombre.Text = r.Name;
            txtEdad.Text = r.Age.ToString();
        }

        private void BtnGuardarArchivo_Click(object sender, EventArgs e)
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "Guardar archivo de datos";
                sfd.Filter = "Datos (*.dat)|*.dat|Todos los archivos (*.*)|*.*";
                sfd.FileName = Path.GetFileName(dataFile);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        // copy data file
                        File.Copy(dataFile, sfd.FileName, true);
                        // copy index with same base name (.idx)
                        var destIdx = Path.ChangeExtension(sfd.FileName, ".idx");
                        if (File.Exists(indexFile)) File.Copy(indexFile, destIdx, true);
                        MessageBox.Show("Archivo guardado correctamente.");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error al guardar: " + ex.Message);
                    }
                }
            }
        }
    }
}
