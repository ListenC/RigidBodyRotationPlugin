using System;
using System.Drawing;
using System.Windows.Forms;
using PEPlugin;
using PEPlugin.Pmd;
using PEPlugin.Pmx;

namespace RigidBodyTransformPlugin
{
    public class Plugin : PEPluginClass
    {
        public Plugin() => m_option = new PEPluginOption(false, true, "刚体变换工具");

        public override void Run(IPERunArgs args)
        {
            var form = new TransformForm(args);
            form.Show();
        }
    }

    public class TransformForm : Form
    {
        private TextBox tbRotX, tbRotY, tbRotZ;
        private TextBox tbMoveX, tbMoveY, tbMoveZ;
        private TextBox tbLog;
        private IPERunArgs args;

        public TransformForm(IPERunArgs args)
        {
            this.args = args;
            InitializeComponent();
        }

        private TextBox AddRow(string labelText, int leftLabel, int leftBox, int leftButton, int top, EventHandler click, Color axisColor, string axisName)
        {
            // RichTextBox 用作标签
            RichTextBox rtb = new RichTextBox
            {
                Left = leftLabel,
                Top = top,
                Width = 140,
                Height = 22,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = this.BackColor,
                ScrollBars = RichTextBoxScrollBars.None
            };

            int axisIndex = labelText.IndexOf(axisName);
            if (axisIndex >= 0)
            {
                rtb.Text = labelText;
                rtb.Select(0, axisIndex);
                rtb.SelectionColor = Color.Black;
                rtb.SelectionFont = new Font("Microsoft YaHei", 9, FontStyle.Regular);

                rtb.Select(axisIndex, axisName.Length);
                rtb.SelectionColor = axisColor;
                rtb.SelectionFont = new Font("Microsoft YaHei", 9, FontStyle.Bold);

                rtb.Select(axisIndex + axisName.Length, labelText.Length - axisIndex - axisName.Length);
                rtb.SelectionColor = Color.Black;
                rtb.SelectionFont = new Font("Microsoft YaHei", 9, FontStyle.Regular);

                rtb.SelectionLength = 0;
            }
            else
            {
                rtb.Text = labelText;
            }

            this.Controls.Add(rtb);

            // 输入框和按钮仍然是 TextBox + Button
            TextBox tb = new TextBox { Left = leftBox, Top = top, Width = 80, Text = "0" };
            Button btn = new Button { Text = "执行", Left = leftButton, Top = top, Width = 80 };
            btn.Click += click;

            this.Controls.Add(tb);
            this.Controls.Add(btn);

            return tb;
        }



        private void InitializeComponent()
        {
            this.Text = "刚体变换工具";
            this.Width = 400;
            this.Height = 450;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;

            int leftLabel = 10, leftBox = 150, leftButton = 250, top = 20;

            tbRotX = AddRow("绕局部 X轴 右旋 (度):", leftLabel, leftBox, leftButton, top, RotateX_Click, Color.Red, "X轴");
            top += 25;
            tbRotY = AddRow("绕局部 Y轴 右旋 (度):", leftLabel, leftBox, leftButton, top, RotateY_Click, Color.Green, "Y轴");
            top += 25;
            tbRotZ = AddRow("绕局部 Z轴 右旋 (度):", leftLabel, leftBox, leftButton, top, RotateZ_Click, Color.Blue, "Z轴");
            top += 25;

            tbMoveX = AddRow("沿局部 X轴 平移:", leftLabel, leftBox, leftButton, top, MoveX_Click, Color.Red, "X轴");
            top += 25;
            tbMoveY = AddRow("沿局部 Y轴 平移:", leftLabel, leftBox, leftButton, top, MoveY_Click, Color.Green, "Y轴");
            top += 25;
            tbMoveZ = AddRow("沿局部 Z轴 平移:", leftLabel, leftBox, leftButton, top, MoveZ_Click, Color.Blue, "Z轴");
            top += 40;

            tbLog = new TextBox
            {
                Left = leftLabel,
                Top = top,
                Width = 350,
                Height = this.Height - top - 20,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical
            };
            this.Controls.Add(tbLog);
        }

        private TextBox AddRow(string label, int leftLabel, int leftBox, int leftButton, int top, EventHandler click, Color color)
        {
            Label lbl = new Label
            {
                Text = label,
                Left = leftLabel,
                Top = top + 2,
                Width = 140,
                ForeColor = color,
                Font = new Font("Microsoft YaHei", 9, FontStyle.Bold) // 加粗
            };

            TextBox tb = new TextBox { Left = leftBox, Top = top, Width = 80, Text = "0" };
            Button btn = new Button { Text = "执行", Left = leftButton, Top = top, Width = 80 };
            btn.Click += click;

            this.Controls.Add(lbl);
            this.Controls.Add(tb);
            this.Controls.Add(btn);
            return tb;
        }

        private void RotateX_Click(object sender, EventArgs e) => RotateSelected(tbRotX, "X");
        private void RotateY_Click(object sender, EventArgs e) => RotateSelected(tbRotY, "Y");
        private void RotateZ_Click(object sender, EventArgs e) => RotateSelected(tbRotZ, "Z");

        private void MoveX_Click(object sender, EventArgs e) => TranslateSelected(tbMoveX, "X");
        private void MoveY_Click(object sender, EventArgs e) => TranslateSelected(tbMoveY, "Y");
        private void MoveZ_Click(object sender, EventArgs e) => TranslateSelected(tbMoveZ, "Z");

        private void RotateSelected(TextBox tb, string axis)
        {
            if (!double.TryParse(tb.Text, out double deg))
            {
                AppendLog("❌ 请输入有效角度。");
                return;
            }

            // ⚠️ 提示：旋转次数过多会累积误差，建议每次旋转角度控制在 ±360° 内
            if (Math.Abs(deg) > 360)
                AppendLog("⚠️ 旋转角度过大，可能导致累积误差，请尽量保持在 ±360° 内");

            var pmx = args.Host.Connector.Pmx.GetCurrentState();
            var selected = args.Host.Connector.View.PmxView.GetSelectedBodyIndices();
            if (selected == null || selected.Length == 0)
            {
                AppendLog("⚠️ 请先在 PMXEditor 中选中刚体。");
                return;
            }

            float rad = (float)(deg * Math.PI / 180.0);

            foreach (var idx in selected)
            {
                var rb = pmx.Body[idx];

                // 当前旋转欧拉转四元数
                Quaternion q = EulerToQuaternion(rb.Rotation.X, rb.Rotation.Y, rb.Rotation.Z);

                // 构建对应轴的局部旋转四元数
                Quaternion qDelta;
                if (axis == "X") qDelta = Quaternion.AngleAxis(rad, new Vector3(1, 0, 0));
                else if (axis == "Y") qDelta = Quaternion.AngleAxis(rad, new Vector3(0, 1, 0));
                else qDelta = Quaternion.AngleAxis(-rad, new Vector3(0, 0, 1)); // Z轴方向反转

                // 局部旋转累乘
                q = q * qDelta;

                // 更新刚体欧拉角
                var euler = QuaternionToEuler(q);
                rb.Rotation.X = euler.X;
                rb.Rotation.Y = euler.Y;
                rb.Rotation.Z = euler.Z;
            }

            args.Host.Connector.Pmx.Update(pmx);
            args.Host.Connector.Form.UpdateList(UpdateObject.Body);
            args.Host.Connector.View.PmxView.UpdateModel();

            AppendLog($"✅ 已对 {selected.Length} 个刚体绕 {axis} 轴局部旋转 {deg}°。");
        }

        private void TranslateSelected(TextBox tb, string axis)
        {
            if (!float.TryParse(tb.Text, out float dist))
            {
                AppendLog("❌ 请输入有效距离。");
                return;
            }

            var pmx = args.Host.Connector.Pmx.GetCurrentState();
            var selected = args.Host.Connector.View.PmxView.GetSelectedBodyIndices();
            if (selected == null || selected.Length == 0)
            {
                AppendLog("⚠️ 请先在 PMXEditor 中选中刚体。");
                return;
            }

            foreach (var idx in selected)
            {
                var rb = pmx.Body[idx];

                Quaternion q = EulerToQuaternion(rb.Rotation.X, rb.Rotation.Y, rb.Rotation.Z);
                Vector3 local;
                if (axis == "X") local = new Vector3(dist, 0, 0);
                else if (axis == "Y") local = new Vector3(0, dist, 0);
                else local = new Vector3(0, 0, dist);

                Vector3 world = q * local; // 四元数旋转向量
                rb.Position.X += world.X;
                rb.Position.Y += world.Y;
                rb.Position.Z += world.Z;
            }

            args.Host.Connector.Pmx.Update(pmx);
            args.Host.Connector.Form.UpdateList(UpdateObject.Body);
            args.Host.Connector.View.PmxView.UpdateModel();

            AppendLog($"✅ 已对 {selected.Length} 个刚体沿 {axis} 轴局部平移 {dist}。");
        }

        private void AppendLog(string msg)
        {
            tbLog.AppendText($"{DateTime.Now:HH:mm:ss} {msg}\r\n");
        }

        #region 自定义四元数和向量

        private struct Vector3
        {
            public float X, Y, Z;
            public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
            public static Vector3 operator *(Quaternion q, Vector3 v)
            {
                Quaternion p = new Quaternion(0, v.X, v.Y, v.Z);
                Quaternion r = q * p * q.Conjugate();
                return new Vector3(r.X, r.Y, r.Z);
            }
        }

        private struct Quaternion
        {
            public float W, X, Y, Z;
            public Quaternion(float w, float x, float y, float z) { W = w; X = x; Y = y; Z = z; }

            public Quaternion Conjugate() => new Quaternion(W, -X, -Y, -Z);
            public static Quaternion operator *(Quaternion a, Quaternion b)
            {
                return new Quaternion(
                    a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
                    a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                    a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                    a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W
                );
            }

            public static Quaternion AngleAxis(float rad, Vector3 axis)
            {
                float half = rad * 0.5f;
                float s = (float)Math.Sin(half);
                return new Quaternion((float)Math.Cos(half), axis.X * s, axis.Y * s, axis.Z * s);
            }
        }

        private static Quaternion EulerToQuaternion(float x, float y, float z)
        {
            float cx = (float)Math.Cos(x * 0.5f), sx = (float)Math.Sin(x * 0.5f);
            float cy = (float)Math.Cos(y * 0.5f), sy = (float)Math.Sin(y * 0.5f);
            float cz = (float)Math.Cos(z * 0.5f), sz = (float)Math.Sin(z * 0.5f);

            Quaternion q = new Quaternion
            {
                W = cy * cx * cz + sy * sx * sz,
                X = cy * sx * cz + sy * cx * sz,
                Y = sy * cx * cz - cy * sx * sz,
                Z = cy * cx * sz - sy * sx * cz
            };
            return q;
        }

        private static Vector3 QuaternionToEuler(Quaternion q)
        {
            Vector3 euler = new Vector3();
            float sinX = -2f * (q.Y * q.Z - q.W * q.X);
            if (Math.Abs(sinX) >= 1f)
                euler.X = (float)(Math.PI / 2 * Math.Sign(sinX));
            else
                euler.X = (float)Math.Asin(sinX);

            euler.Y = (float)Math.Atan2(q.X * q.Z + q.W * q.Y, 0.5f - (q.Y * q.Y + q.X * q.X));
            euler.Z = (float)Math.Atan2(q.X * q.Y + q.W * q.Z, 0.5f - (q.X * q.X + q.Z * q.Z));
            return euler;
        }

        #endregion
    }
}
