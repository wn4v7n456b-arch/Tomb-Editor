using DarkUI.Docking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Forms;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ToolWindows
{
    public partial class RoomOptions : DarkToolWindow
    {
        private readonly Editor _editor;

        public RoomOptions()
        {
            InitializeComponent();
            CommandHandler.AssignCommandsToControls(Editor.Instance, this, toolTip);

            _editor = Editor.Instance;
            _editor.EditorEventRaised += EditorEventRaised;

            // A hack to edit textbox size
            tbRoomTags.AutoSize = false;
            tbRoomTags.Height = 23;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _editor.EditorEventRaised -= EditorEventRaised;
            if (disposing && components != null)
                components.Dispose();
            base.Dispose(disposing);
        }


        // Editing is transactional: Cancel does not mutate the room, and
        // Reset only affects the working copy until OK is pressed.
        private void butAshaWaterProperties_Click(object sender, EventArgs e)
        {
            var room = _editor.SelectedRoom;
            if (room == null || room.Properties.Type != RoomType.Water ||
                _editor.Level.Settings.GameVersion.Native() != TRVersion.Game.TR4)
                return;

            var working = room.Properties.Clone();
            using var dialog = new System.Windows.Forms.Form
            {
                Text = "Asha Water Properties",
                ClientSize = new System.Drawing.Size(500, 650),
                StartPosition = System.Windows.Forms.FormStartPosition.CenterParent,
                FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog,
                MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false,
                BackColor = System.Drawing.Color.FromArgb(48, 48, 48),
                ForeColor = System.Drawing.Color.Gainsboro,
                AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
            };
            var grid = new System.Windows.Forms.TableLayoutPanel
            {
                Dock = System.Windows.Forms.DockStyle.Fill, ColumnCount = 2,
                AutoScroll = true, Padding = new System.Windows.Forms.Padding(12)
            };
            grid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 65));
            grid.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 35));
            dialog.Controls.Add(grid);
            var resetActions = new List<Action<RoomProperties>>();
            void Row(string label, System.Windows.Forms.Control control)
            {
                int row = grid.RowCount++;
                grid.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 33));
                grid.Controls.Add(new System.Windows.Forms.Label
                {
                    Text = label, AutoSize = true,
                    Anchor = System.Windows.Forms.AnchorStyles.Left
                }, 0, row);
                control.Dock = System.Windows.Forms.DockStyle.Fill;
                grid.Controls.Add(control, 1, row);
            }
            void Number(string label, float minimum, float maximum, decimal increment,
                Func<RoomProperties, float> get, Action<RoomProperties, float> set)
            {
                var input = new System.Windows.Forms.NumericUpDown
                {
                    Minimum = (decimal)minimum, Maximum = (decimal)maximum,
                    Increment = increment, DecimalPlaces = increment < 1 ? 3 : 0
                };
                void Load(RoomProperties p)
                {
                    float value = get(p);
                    input.Value = (decimal)Math.Clamp(float.IsFinite(value) ? value : minimum, minimum, maximum);
                }
                Load(working);
                input.ValueChanged += (s, a) => set(working, (float)input.Value);
                resetActions.Add(Load);
                Row(label, input);
            }
            void Toggle(string label, Func<RoomProperties, bool> get, Action<RoomProperties, bool> set)
            {
                var input = new System.Windows.Forms.CheckBox { Checked = get(working) };
                input.CheckedChanged += (s, a) => set(working, input.Checked);
                resetActions.Add(p => input.Checked = get(p));
                Row(label, input);
            }
            void Colour(string label, Func<RoomProperties, Vector3> get, Action<RoomProperties, Vector3> set)
            {
                var button = new System.Windows.Forms.Button { Text = "Choose...", UseVisualStyleBackColor = false };
                int Channel(float value) => (int)Math.Round(255 * Math.Clamp(float.IsFinite(value) ? value : 0, 0, 1));
                void Load(RoomProperties p)
                {
                    var c = get(p);
                    button.BackColor = System.Drawing.Color.FromArgb(Channel(c.X), Channel(c.Y), Channel(c.Z));
                    button.ForeColor = button.BackColor.GetBrightness() < 0.5f ? System.Drawing.Color.White : System.Drawing.Color.Black;
                }
                Load(working);
                button.Click += (s, a) =>
                {
                    using var picker = new System.Windows.Forms.ColorDialog { Color = button.BackColor, FullOpen = true };
                    if (picker.ShowDialog(dialog) != System.Windows.Forms.DialogResult.OK) return;
                    set(working, new Vector3(picker.Color.R / 255.0f, picker.Color.G / 255.0f, picker.Color.B / 255.0f));
                    Load(working);
                };
                resetActions.Add(p => { set(working, get(p)); Load(p); });
                Row(label, button);
            }
            Row("Water tint: existing room ambient", new System.Windows.Forms.Panel
            {
                BackColor = panelRoomAmbientLight.BackColor
            });
            Toggle("Underwater fog", p => p.AshaWaterFogEnabled, (p, v) => p.AshaWaterFogEnabled = v);
            Number("Fog density", 0f, 4f, 0.05m, p => p.AshaWaterFogDensity, (p, v) => p.AshaWaterFogDensity = v);
            Number("Visibility distance (world units)", 256f, 65536f, 256m, p => p.AshaWaterVisibility, (p, v) => p.AshaWaterVisibility = v);
            Number("Absorption multiplier", 0f, 4f, 0.05m, p => p.AshaWaterAbsorption, (p, v) => p.AshaWaterAbsorption = v);
            if (working.FlagNoCaustics)
                Row("Room caustics disabled (No caustics)", new System.Windows.Forms.Label { Text = "Off", AutoSize = true });
            Colour("Caustic colour", p => p.AshaWaterCausticColor, (p, v) => p.AshaWaterCausticColor = v);
            Number("Caustic intensity", 0f, 4f, 0.05m, p => p.AshaWaterCausticIntensity, (p, v) => p.AshaWaterCausticIntensity = v);
            Number("Shimmer intensity", 0f, 1f, 0.01m, p => p.AshaWaterShimmerIntensity, (p, v) => p.AshaWaterShimmerIntensity = v);
            Number("Shimmer speed", 0f, 4f, 0.05m, p => p.AshaWaterShimmerSpeed, (p, v) => p.AshaWaterShimmerSpeed = v);
            Colour("Volumetric ray colour", p => p.AshaWaterRayColor, (p, v) => p.AshaWaterRayColor = v);
            Number("Volumetric ray intensity", 0f, 2f, 0.025m, p => p.AshaWaterRayIntensity, (p, v) => p.AshaWaterRayIntensity = v);
            Number("Light penetration depth (world units)", 64f, 32768f, 64m, p => p.AshaWaterLightDepth, (p, v) => p.AshaWaterLightDepth = v);
            Number("Surface roughness", 0f, 1f, 0.01m, p => p.AshaWaterSurfaceRoughness, (p, v) => p.AshaWaterSurfaceRoughness = v);
            Number("Micro-ripple strength", 0f, 1f, 0.01m, p => p.AshaWaterMicroRipples, (p, v) => p.AshaWaterMicroRipples = v);
            Number("Surface highlight intensity", 0f, 2f, 0.05m, p => p.AshaWaterSurfaceHighlights, (p, v) => p.AshaWaterSurfaceHighlights = v);
            Row("Connected pools share surface settings", new System.Windows.Forms.Label { Text = "Shared", AutoSize = true });
            var reset = new System.Windows.Forms.Button { Text = "Reset to defaults", AutoSize = true };
            reset.Click += (s, a) =>
            {
                var defaults = new RoomProperties();
                foreach (var action in resetActions) action(defaults);
            };
            var buttons = new System.Windows.Forms.FlowLayoutPanel
            {
                Dock = System.Windows.Forms.DockStyle.Bottom, Height = 38,
                FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft
            };
            var ok = new System.Windows.Forms.Button { Text = "OK", DialogResult = System.Windows.Forms.DialogResult.OK };
            var cancel = new System.Windows.Forms.Button { Text = "Cancel", DialogResult = System.Windows.Forms.DialogResult.Cancel };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(reset);
            dialog.Controls.Add(buttons);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(this) != System.Windows.Forms.DialogResult.OK) return;
            _editor.UndoManager.Push(new List<UndoRedoInstance> { new RoomPropertyUndoInstance(_editor.UndoManager, room) });
            room.Properties.AshaWaterFogEnabled = working.AshaWaterFogEnabled;
            room.Properties.AshaWaterFogDensity = working.AshaWaterFogDensity;
            room.Properties.AshaWaterVisibility = working.AshaWaterVisibility;
            room.Properties.AshaWaterAbsorption = working.AshaWaterAbsorption;
            room.Properties.AshaWaterCausticColor = working.AshaWaterCausticColor;
            room.Properties.AshaWaterCausticIntensity = working.AshaWaterCausticIntensity;
            room.Properties.AshaWaterShimmerIntensity = working.AshaWaterShimmerIntensity;
            room.Properties.AshaWaterShimmerSpeed = working.AshaWaterShimmerSpeed;
            room.Properties.AshaWaterRayColor = working.AshaWaterRayColor;
            room.Properties.AshaWaterRayIntensity = working.AshaWaterRayIntensity;
            room.Properties.AshaWaterLightDepth = working.AshaWaterLightDepth;
            _editor.RoomPropertiesChange(room);
        }

        private int GetFlipMapSelectedIndex(Room room)
        {
            return room.Alternated ? ((comboFlipMap.Items.Count - 1 <= room.AlternateGroup) ? -1 : room.AlternateGroup + 1) : 0;
        }

        private void EditorEventRaised(IEditorEvent obj)
        {
            // Disable version-specific controls
            if (obj is Editor.InitEvent ||
                obj is Editor.GameVersionChangedEvent ||
                obj is Editor.LevelChangedEvent)
            {
                bool isTR4orNG = _editor.Level.Settings.GameVersion.Native() == TRVersion.Game.TR4;
                bool isNGorTEN = _editor.Level.Settings.GameVersion is TRVersion.Game.TRNG or TRVersion.Game.TombEngine;
                bool supportsLensflare = _editor.Level.Settings.GameVersion.SupportsLensflare();
                bool supportsReverb = _editor.Level.Settings.GameVersion.SupportsReverberation();
                bool isTR1 = _editor.Level.Settings.GameVersion.Native() == TRVersion.Game.TR1;
                bool isTEN = _editor.Level.Settings.GameVersion is TRVersion.Game.TombEngine;
                bool isTRX = _editor.Level.Settings.GameVersion.IsTRX();

                cbHorizon.Enabled = !isTR1 || isTRX;
                cbFlagOutside.Enabled = !isTR1 || isTRX;
                cbFlagCold.Enabled = isNGorTEN || isTRX;
                cbFlagDamage.Enabled = isNGorTEN || isTRX;
                cbFlagNoCaustics.Enabled = isTEN;
                cbNoLensflare.Enabled = supportsLensflare;
                comboReverberation.Enabled = supportsReverb;
                comboReverberation.SelectedIndexChanged -= comboReverberation_SelectedIndexChanged; // Prevent SelectedIndexChanged event from DataSource assignment in next line
                comboReverberation.DataSource = isTR4orNG && _editor.Level.Settings.GameEnableExtraReverbPresets ? StringEnums.ExtraReverberationTypes : StringEnums.ReverberationTypes;
                comboReverberation.SelectedIndexChanged += comboReverberation_SelectedIndexChanged;
                comboReverberation.SelectedIndex = _editor.SelectedRoom.Properties.Reverberation < comboReverberation.Items.Count ? _editor.SelectedRoom.Properties.Reverberation : -1;
                comboReverberation.DropDownWidth = isTR4orNG && _editor.Level.Settings.GameEnableExtraReverbPresets ? 121 : 71;
                comboLightEffect.Enabled = !isTR1;
                numLightEffectStrength.Enabled = !isTR1;

                RepopulateRoomTypes();
                RepopulateFlipmapList();

                comboFlipMap.SelectedIndex = GetFlipMapSelectedIndex(_editor.SelectedRoom);
            }

            // Update the room list
            if (obj is Editor.InitEvent || obj is Editor.RoomListChangedEvent)
            {
                // Adjust the amount of entries in the combo list
                while (comboRoom.Items.Count > _editor.Level.Rooms.GetLength(0))
                    comboRoom.Items.RemoveAt(comboRoom.Items.Count - 1);
                while (comboRoom.Items.Count < _editor.Level.Rooms.GetLength(0))
                    comboRoom.Items.Add("");

                // Update the room list
                for (int i = 0; i < _editor.Level.Rooms.GetLength(0); i++)
                    if (_editor.Level.Rooms[i] != null)
                        comboRoom.Items[i] = i + ": " + _editor.Level.Rooms[i].Name;
                    else
                        comboRoom.Items[i] = i + ": --- Empty room ---";
            }

            // Update taglist
            if (obj is Editor.LevelChangedEvent || obj is Editor.SelectedRoomChangedEvent)
            {
                tbRoomTags.AutocompleteWords.Clear();
                foreach (var room in (_editor.Level.Rooms))
                    if (room != null && room.ExistsInLevel)
                        tbRoomTags.AutocompleteWords.AddRange(room.Properties.Tags.Except(tbRoomTags.AutocompleteWords));
            }

            // Update the room property controls
            if (obj is Editor.InitEvent || obj is Editor.SelectedRoomChangedEvent || obj is Editor.LevelChangedEvent ||
                _editor.IsSelectedRoomEvent(obj as Editor.RoomPropertiesChangedEvent))
            {
                Room room = _editor.SelectedRoom;
                if (obj is Editor.InitEvent || obj is Editor.SelectedRoomChangedEvent)
                    comboRoom.SelectedIndex = _editor.Level.Rooms.ReferenceIndexOf(room);

                // Update the state of other controls
                ReadRoomType();
                butAshaWaterProperties.Enabled = room.Properties.Type == RoomType.Water && _editor.Level.Settings.GameVersion.Native() == TRVersion.Game.TR4;
                panelRoomAmbientLight.BackColor = (room.Properties.AmbientLight * new Vector3(0.5f, 0.5f, 0.5f)).ToWinFormsColor();
                comboReverberation.SelectedIndex = room.Properties.Reverberation < comboReverberation.Items.Count ? room.Properties.Reverberation : -1;
                comboPortalShade.SelectedIndex = (int)room.Properties.LightInterpolationMode;
                comboLightEffect.SelectedIndex = (int)room.Properties.LightEffect;
                numLightEffectStrength.Value = room.Properties.LightEffectStrength;
                cbFlagCold.Checked = room.Properties.FlagCold;
                cbFlagDamage.Checked = room.Properties.FlagDamage;
                cbFlagOutside.Checked = room.Properties.FlagOutside;
                cbFlagNoCaustics.Checked = room.Properties.FlagNoCaustics;
                cbHorizon.Checked = room.Properties.FlagHorizon;
                cbNoLensflare.Checked = room.Properties.FlagNoLensflare;
                cbNoPathfinding.Checked = room.Properties.FlagExcludeFromPathFinding;
                butHidden.Checked = room.Properties.Hidden;

                if (!tbRoomTags.ReadOnly) // Only update tags field if we're not in the process of editing
                {
                    if (room.Properties.Tags.Count > 0)
                        tbRoomTags.Text = string.Join(" ", room.Properties.Tags);
                    else
                        tbRoomTags.Text = "";
                }

                if (room.AlternateBaseRoom != null)
                {
                    butLocked.Enabled = false;
                    butLocked.Checked = room.AlternateBaseRoom.Properties.Locked;
                }
                else
                {
                    butLocked.Enabled = true;
                    butLocked.Checked = room.Properties.Locked;
                }

                comboFlipMap.SelectedIndex = GetFlipMapSelectedIndex(room);
            }

            // Activate default control
            if (obj is Editor.DefaultControlActivationEvent)
            {
                if (DockPanel != null && ((Editor.DefaultControlActivationEvent)obj).ContainerName == GetType().Name)
                {
                    MakeActive();
                    comboRoom.Search();
                }
            }

            // Update tooltip texts
            if (obj is Editor.ConfigurationChangedEvent)
            {
                if (((Editor.ConfigurationChangedEvent)obj).UpdateKeyboardShortcuts)
                    CommandHandler.AssignCommandsToControls(_editor, this, toolTip, true);
            }
        }

        private void RepopulateFlipmapList()
        {
            var index = comboFlipMap.SelectedIndex;

            comboFlipMap.Items.Clear();
            comboFlipMap.Items.Add("None");

            int flipmapCount = (_editor.Level.Settings.GameVersion == TRVersion.Game.TombEngine) ? byte.MaxValue : 15;

            for (int i = 0; i < flipmapCount; i++)
                comboFlipMap.Items.Add(i.ToString());

            comboFlipMap.SelectedIndex = (comboFlipMap.Items.Count - 1 <= index) ? -1 : index;
        }

        private void RepopulateRoomTypes()
        {
            // Repopulate room type
            comboRoomType.Items.Clear();
            comboRoomType.Items.Add("Normal");
            comboRoomType.Items.Add("Water");

            if (_editor.Level.Settings.GameVersion == TRVersion.Game.TR3 ||
                _editor.Level.IsTRX ||
                _editor.Level.IsNG ||
                _editor.Level.IsTombEngine)
                comboRoomType.Items.Add("Quicksand");

            if (_editor.Level.IsNG)
                StringEnums.NGRoomTypes.ForEach(i => comboRoomType.Items.Add(i));

            ReadRoomType();

            // Repopulate room effect type
            bool isTR2 = _editor.Level.Settings.GameVersion.Native() == TRVersion.Game.TR2;
            var list = new List<string>()
            {
                "None",
                "Default",
                "Reflection",
                "Glow",
                isTR2 ? "Flicker" : "Move",       // Show as flicker for TR2
                isTR2 ? "Sunset" : "Glow & Move", // Show as sunset for TR2
                "Mist"
            };

            var backupIndex = comboLightEffect.SelectedIndex;
            comboLightEffect.Items.Clear();
            list.ForEach(i => comboLightEffect.Items.Add(i));
            comboLightEffect.SelectedIndex = backupIndex;
        }

        private void WriteRoomType()
        {
            RoomType newType;
            byte newStrength = 0;

            switch (comboRoomType.SelectedIndex)
            {
                case -1:
                    // Wrong type, do nothing
                    return;
                case 0:
                    newType = RoomType.Normal;
                    break;
                case 1:
                    newType = RoomType.Water;
                    break;
                case 2:
                    newType = RoomType.Quicksand;
                    break;
                default:
                    if (comboRoomType.SelectedIndex <= 6)
                    {
                        newType = RoomType.Rain;
                        newStrength = (byte)(comboRoomType.SelectedIndex - 3);
                    }
                    else
                    {
                        newType = RoomType.Snow;
                        newStrength = (byte)(comboRoomType.SelectedIndex - 7);
                    }
                    break;
            }

            if (_editor.SelectedRoom.Properties.Type != newType || _editor.SelectedRoom.Properties.TypeStrength != newStrength)
            {
                _editor.SelectedRoom.Properties.Type = newType;
                _editor.SelectedRoom.Properties.TypeStrength = newStrength;
                _editor.RoomPropertiesChange(_editor.SelectedRoom);
            }
        }

        private void ReadRoomType()
        {
            var room = _editor.SelectedRoom;

            // Cleverly switch room types dependent on game version.
            // We disable rain/snow types for TombEngine because it is expected to set these options with triggers and/or script.

            int roomType = -1;
            if (room.Properties.Type == RoomType.Quicksand &&
                (_editor.Level.Settings.GameVersion != TRVersion.Game.TR3 &&
                 _editor.Level.Settings.GameVersion != TRVersion.Game.TRNG &&
                 _editor.Level.Settings.GameVersion != TRVersion.Game.TombEngine &&
                 !_editor.Level.IsTRX))
                roomType = -1;
            else if ((room.Properties.Type == RoomType.Rain || room.Properties.Type == RoomType.Snow) &&
                     _editor.Level.Settings.GameVersion != TRVersion.Game.TRNG)
                roomType = -1;
            else
            {
                switch (room.Properties.Type)
                {
                    case RoomType.Normal:
                        roomType = 0;
                        break;
                    case RoomType.Water:
                        roomType = 1;
                        break;
                    case RoomType.Quicksand:
                        roomType = 2;
                        break;
                    case RoomType.Rain:
                        roomType = 3 + room.Properties.TypeStrength;
                        break;
                    case RoomType.Snow:
                        roomType = 7 + room.Properties.TypeStrength;
                        break;
                }
            }

            comboRoomType.SelectedIndex = roomType;

            // If selected type is -1 it means this room type is unsupported in current version. Throw a message about it.
            if (roomType == -1)
                _editor.SendMessage("Current room type is not supported in this engine version.\nChange it manually or switch engine version.", PopupType.Warning);

        }

        private void comboRoom_SelectedIndexChanged(object sender, EventArgs e)
        {
            Room selectedRoom = _editor.Level.Rooms[comboRoom.SelectedIndex];
            if (selectedRoom == null)
                EditorActions.MakeNewRoom(comboRoom.SelectedIndex);
            else
                _editor.SelectRoom(selectedRoom);
        }

        private void comboFlipMap_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_editor.SelectedRoom == null || comboFlipMap.SelectedIndex == -1)
                return;

            var room = _editor.SelectedRoom;
            short alternateGroupIndex = (short)(comboFlipMap.SelectedIndex - 1);

            if (room.Alternated)
            {
                if (alternateGroupIndex == -1)
                { // Delete flipped room
                    EditorActions.AlternateRoomDisableWithWarning(room, this);
                }
                else
                { // Change flipped map number, not much to do here
                    if (room.AlternateGroup != alternateGroupIndex &&
                        room.AlternateOpposite.AlternateGroup != alternateGroupIndex)
                    {

                        room.AlternateGroup = alternateGroupIndex;
                        room.AlternateOpposite.AlternateGroup = alternateGroupIndex;
                        _editor.RoomPropertiesChange(room);
                        _editor.RoomPropertiesChange(room.AlternateOpposite);
                    }
                }
            }
            else
            {
                if (alternateGroupIndex != -1)
                {// Create a new flipped room
                    EditorActions.AlternateRoomEnable(room, alternateGroupIndex);
                }
            }

            // Update combo box even if nothing changed internally
            // to correct invalid user input
            EditorEventRaised(new Editor.RoomPropertiesChangedEvent { Room = room });
        }

        private void comboReverberation_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_editor.SelectedRoom.Properties.Reverberation == comboReverberation.SelectedIndex)
                return;

            // Show extra tooltips in case reverb modes are extended
            if (_editor.Level.Settings.GameEnableExtraReverbPresets && comboReverberation.SelectedIndex > 0)
                toolTip.SetToolTip(comboReverberation, comboReverberation.Text);
            else
                toolTip.SetToolTip(comboReverberation, string.Empty);

            _editor.SelectedRoom.Properties.Reverberation = (byte)comboReverberation.SelectedIndex;
            _editor.RoomPropertiesChange(_editor.SelectedRoom);
        }

        private void numLightEffectStrength_ValueChanged(object sender, EventArgs e)
        {
            _editor.SelectedRoom.Properties.LightEffectStrength = (byte)numLightEffectStrength.Value;
            _editor.RoomPropertiesChange(_editor.SelectedRoom);
        }

        private void comboRoomType_SelectedIndexChanged(object sender, EventArgs e) => WriteRoomType();

        private void comboLightEffect_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_editor.SelectedRoom.Properties.LightEffect == (RoomLightEffect)comboLightEffect.SelectedIndex)
                return;

            _editor.SelectedRoom.Properties.LightEffect = (RoomLightEffect)comboLightEffect.SelectedIndex;
            _editor.RoomPropertiesChange(_editor.SelectedRoom);
        }

        private void comboPortalShade_SelectedIndexChanged(object sender, EventArgs e)
        {

            if (_editor.SelectedRoom.Properties.LightInterpolationMode == (RoomLightInterpolationMode)comboPortalShade.SelectedIndex)
                return;

            _editor.SelectedRoom.Properties.LightInterpolationMode = (RoomLightInterpolationMode)comboPortalShade.SelectedIndex;
            _editor.RoomPropertiesChange(_editor.SelectedRoom);
        }

        private void TbTags_TextChanged(object sender, EventArgs e)
        {
            if (_editor.SelectedRoom == null)
                return;

            tbRoomTags.ReadOnly = true; // Prevent textbox from internally recalling this event

            _editor.SelectedRoom.Properties.Tags = tbRoomTags.Text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            _editor.RoomPropertiesChange(_editor.SelectedRoom);

            tbRoomTags.ReadOnly = false; // Re-enable editing
        }

    }
}
