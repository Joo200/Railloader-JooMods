using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.MapEditor;
using Model.Ops;
using Model.Ops.Data;
using SignalsEverywhere.Data;
using Track;
using UI.Builder;
using UI.Common;
using UI.Windows;
using UnityEngine;
using SignalsEverywhere.Panel;

namespace SignalsEverywhere.MapEditor;

public class MapEditorSignalsWindow : MonoBehaviour, IBuilderWindow
{
    private UIPanel _panel;
    public string Identifier => "MapEditorSignals";
    public UIBuilderAssets BuilderAssets { get; set; } = WindowManager.Shared.builderAssets;

    public WindowConfig Config => new(DefaultSize, DefaultPosition, Sizing);

    public Window Window => GetComponent<Window>();
    public string Title => "Signals Map Editor";
    public Vector2Int DefaultSize => new(1000, 600);
    public Window.Position DefaultPosition => Window.Position.Center;
    public Window.Sizing Sizing => Window.Sizing.Resizable(DefaultSize);

    private SignalsDataDTO _data = new();
    private object? _selectedObject;
    private string? _selectedId;
    private string? _selectedSection;
    private string? _selectedModule;

    public static MapEditorSignalsWindow? Shared = null;

    private static readonly Type? _opsInspectorType = typeof(MapEditorController).Assembly.GetType("Game.MapEditor.OpsInspector");
    private static readonly MethodInfo? _buildSpanEndpointField = _opsInspectorType?.GetMethod("BuildSpanEndpointField", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(UIPanelBuilder), typeof(MapEditorInspectorContext), typeof(Graph), typeof(TrackSpanDTO), typeof(string), typeof(SpanEndpoint), typeof(SpanEndpoint) }, null);

    private static void NativeBuildSpanEndpointField(UIPanelBuilder builder, MapEditorInspectorContext context, Graph graph, TrackSpanDTO span, string label, SpanEndpoint end, SpanEndpoint armedEnd)
    {
        _buildSpanEndpointField?.Invoke(null, new object[] { builder, context, graph, span, label, end, armedEnd });
    }

    public void Build(UIPanelBuilder builder)
    {
        builder.HStack(h =>
        {
            h.VStack(left => PopulateTreeView(left));
            h.VStack(right => PopulateInspector(right));
        });
    }

    private void Populate()
    {
        _panel?.Dispose();
        var window = Window;
        if (window != null)
        {
            window.Title = Title;
            _panel = UIPanel.Create(window.contentRectTransform, BuilderAssets, Build);
        }
    }

    private void Awake()
    {
        Shared = this;
    }

    private void OnEnable()
    {
        if (SignalsEverywhere.Shared != null)
        {
            _data = SignalsEverywhere.Shared.GetMergedSignalsData();
        }
        Populate();
    }

    private void OnDestroy()
    {
        _panel?.Dispose();
        if (Shared == this) Shared = null;
    }

    private void PopulateTreeView(UIPanelBuilder builder)
    {
        if (_data == null)
        {
            builder.AddLabel("No data loaded");
            return;
        }

        try
        {
            builder.VScrollView(scroll =>
            {
                if ((object)scroll == null) return;
                scroll.AddSection("Signals Hierarchy", section =>
                {
                    if ((object)section == null) return;
                    if (_data.Signals != null)
                    {
                        foreach (var sectionKvp in _data.Signals)
                        {
                            var sectionName = sectionKvp.Key;
                            if (sectionName == null) continue;
                            section.HStack(h =>
                            {
                                h.AddLabel(sectionName);
                                h.AddButton("+", () => AddModule(sectionName));
                            });
                            
                            if (sectionKvp.Value != null)
                            {
                                foreach (var moduleKvp in sectionKvp.Value)
                                {
                                    var moduleName = moduleKvp.Key;
                                    if (moduleName == null) continue;
                                    if (moduleKvp.Value != null)
                                    {
                                        moduleKvp.Value.Blocks ??= new();
                                        moduleKvp.Value.AutoSignals ??= new();
                                        moduleKvp.Value.PredicateSignals ??= new();
                
                                        section.HStack(h =>
                                        {
                                            if ((object)h == null) return;
                                            h.AddLabel("  " + moduleName);
                                            h.AddButton("Select", () => Select(moduleKvp.Value, moduleName, sectionName, moduleName));
                                            h.AddButton("X", () => { sectionKvp.Value.Remove(moduleName); TryRebuild(); });
                                        });
                                        
                                        AddCategory(section, "    Blocks", moduleKvp.Value.Blocks, sectionName, moduleName);
                                        AddCategory(section, "    Auto Signals", moduleKvp.Value.AutoSignals, sectionName, moduleName);
                                        AddCategory(section, "    Predicate Signals", moduleKvp.Value.PredicateSignals, sectionName, moduleName);
                                    }
                                }
                            }
                        }
                    }
                    
                    section.AddButton("+ Add Section", AddSection);
                });
            });
        }
        catch (Exception ex)
        {
            builder.AddLabel("Error building tree: " + ex.Message);
            Serilog.Log.Error(ex, "Error building tree");
        }
    }

    private void AddCategory<T>(UIPanelBuilder builder, string label, Dictionary<string, T> items, string sectionName, string moduleName)
    {
        if (items == null || items.Count == 0) return;
        builder.AddLabel(label);
        foreach (var kvp in items.ToList())
        {
            builder.HStack(h =>
            {
                if ((object)h == null) return;
                h.AddButton("      " + kvp.Key, () => Select(kvp.Value!, kvp.Key, sectionName, moduleName));
                h.AddButton("X", () => { items.Remove(kvp.Key); TryRebuild(); });
            });
        }
    }

    private void Select(object obj, string id, string section, string module)
    {
        if (MapEditorController.Shared != null && MapEditorController.Shared.EndpointAssign.HasValue)
        {
            MapEditorController.Shared.DisarmEndpointAssign();
        }

        _selectedObject = obj;
        _selectedId = id;
        _selectedSection = section;
        _selectedModule = module;
        
        if (SignalsEverywhere.Shared != null)
        {
            SignalsEverywhere.Shared.SaveSignalsData(_data);
        }
        
        TryRebuild();
    }

    private void PopulateInspector(UIPanelBuilder builder)
    {
        if (_data == null) return;
        
        try
        {
            builder.VScrollView(scroll =>
            {
                if ((object)scroll == null) return;
                if (_selectedObject == null)
                {
                    scroll.AddLabel("Select an object to edit");
                    return;
                }
    
                scroll.AddTitle($"Editing: {_selectedId}", "");
    
                if (_selectedObject is BlockDTO block)
                {
                    PopulateBlockInspector(scroll, block);
                }
                else if (_selectedObject is AutoSignalDTO autoSignal)
                {
                    PopulateSignalInspector(scroll, autoSignal);
                }
                else if (_selectedObject is PredicateSignalDTO predicateSignal)
                {
                    PopulateSignalInspector(scroll, predicateSignal);
                }
                else if (_selectedObject is ModuleDTO module)
                {
                    PopulateModuleInspector(scroll, module);
                }
                else if (_selectedObject is InterlockingDTO interlocking)
                {
                    PopulateInterlockingInspector(scroll, interlocking);
                }
                else if (_selectedObject is IntermediateDTO intermediate)
                {
                    PopulateIntermediateInspector(scroll, intermediate);
                }
                else if (_selectedObject is CrossoverDTO crossover)
                {
                    PopulateCrossoverInspector(scroll, crossover);
                }
            });
        }
        catch (Exception ex)
        {
            builder.AddLabel("Error building inspector: " + ex.Message);
            Serilog.Log.Error(ex, "Error building inspector");
        }
    }

    private void PopulateInterlockingInspector(UIPanelBuilder builder, InterlockingDTO interlocking)
    {
        builder.AddSection("Interlocking Settings", section =>
        {
            section.AddInputField("Display Name", val => interlocking.DisplayName = val, interlocking.DisplayName ?? "");
            section.AddLabel("Switch Sets: " + interlocking.SwitchSets.Count);
            // More detailed editing could be added here
        });
    }

    private void PopulateIntermediateInspector(UIPanelBuilder builder, IntermediateDTO intermediate)
    {
        builder.AddSection("Intermediate Settings", section =>
        {
            section.AddLabel("Blocks: " + intermediate.Blocks.Count);
            section.AddLabel("Signals: " + intermediate.Signals.Count);
        });
    }

    private void PopulateCrossoverInspector(UIPanelBuilder builder, CrossoverDTO crossover)
    {
        builder.AddSection("Crossover Settings", section =>
        {
            section.AddInputField("Display Name", val => crossover.DisplayName = val, crossover.DisplayName ?? "");
        });
    }

    private MapEditorInspectorContext Create()
    {
        return new MapEditorInspectorContext(MapEditorController.Shared.MapEditor, MapEditorController.Shared, TryRebuild, () => { });
    }

    private void PopulateBlockInspector(UIPanelBuilder builder, BlockDTO block)
    {
        var context = Create();
        builder.AddSection("Spans", section =>
        {
            for (int i = 0; i < block.Locations.Count; i++)
            {
                var span = block.Locations[i];
                var index = i;
                section.AddLabel($"Span {index + 1}");
                var endpointAssign = MapEditorController.Shared.EndpointAssign;
                bool isArmed = endpointAssign.HasValue && endpointAssign.Value.Item1 == span;
                SpanEndpoint armedEnd = isArmed ? endpointAssign.Value.Item2 : SpanEndpoint.None;
                NativeBuildSpanEndpointField(section, context, Graph.Shared, span, "Lower", SpanEndpoint.Lower, armedEnd);
                NativeBuildSpanEndpointField(section, context, Graph.Shared, span, "Upper", SpanEndpoint.Upper, armedEnd);
                section.AddField("Length", TrackSpanReferences.TryResolveSpanLength(Graph.Shared, span, out var length) ? $"{length:F1} m" : "(unresolved)");
            }
            section.AddButton("+ Add Span", () => { block.Locations.Add(new TrackSpanDTO()); TryRebuild(); });
        });
    }

    private void PopulateSignalInspector(UIPanelBuilder builder, SignalDTO signal)
    {
        builder.AddSection("Signal Settings", section =>
        {
            section.AddInputField("Model Type", val => signal.ModelType = val, signal.ModelType);
            section.AddDropdown(new List<string> { "Single", "Double", "Triple" }, 
                GetIndex(new[] { "Single", "Double", "Triple" }, signal.HeadConfiguration), 
                idx => signal.HeadConfiguration = new[] { "Single", "Double", "Triple" }[idx]);
            section.AddDropdown(new List<string> { "Left", "Right" }, 
                GetIndex(new[] { "Left", "Right" }, signal.Direction), 
                idx => signal.Direction = new[] { "Left", "Right" }[idx]);
            
            section.HStack(h =>
            {
                h.AddLabel("Location");
                h.AddButton("Pick from Map", () => PickSignalLocation(signal));
            });
            if (signal.Location != null)
            {
                // section.AddLabel($"{signal.Location.Anchor.Location.locationString}");
            }

            section.AddToggle(() => signal.LeftSide, val => signal.LeftSide = val);
            section.AddInputField("Offset", val => { if (int.TryParse(val, out int o)) signal.Offset = o; }, signal.Offset.ToString());
        });
    }

    private void PopulateModuleInspector(UIPanelBuilder builder, ModuleDTO module)
    {
        builder.AddSection("Module Components", section =>
        {
            section.AddButton("Add Block", () => AddToModule(module.Blocks, new BlockDTO()));
            section.AddButton("Add Auto Signal", () => AddToModule(module.AutoSignals, new AutoSignalDTO()));
            section.AddButton("Add Predicate Signal", () => AddToModule(module.PredicateSignals, new PredicateSignalDTO()));
            
            if (module.Interlocking == null)
                section.AddButton("Add Interlocking", () => { module.Interlocking = new InterlockingDTO(); TryRebuild(); });
            if (module.Intermediate == null)
                section.AddButton("Add Intermediate", () => { module.Intermediate = new IntermediateDTO(); TryRebuild(); });
            if (module.Crossover == null)
                section.AddButton("Add Crossover", () => { module.Crossover = new CrossoverDTO(); TryRebuild(); });
        });
    }

    private void AddToModule<T>(Dictionary<string, T> dict, T newItem) where T : new()
    {
        string id = "new_" + typeof(T).Name.Replace("DTO", "").ToLower() + "_" + (dict.Count + 1);
        dict[id] = newItem;
        TryRebuild();
    }

    private void PickSignalLocation(SignalDTO signal)
    {
      //  MapEditorController.Shared.ArmBuiltinAnchorAssign(signal.Location);
    }

    private int GetIndex(string[] options, string value)
    {
        int idx = Array.IndexOf(options, value);
        return idx < 0 ? 0 : idx;
    }

    private void AddSection()
    {
        _data.Signals["New Section " + (_data.Signals.Count + 1)] = new Dictionary<string, ModuleDTO>();
        TryRebuild();
    }

    private void AddModule(string sectionName)
    {
        var modules = _data.Signals[sectionName];
        modules["New Module " + (modules.Count + 1)] = new ModuleDTO();
        TryRebuild();
    }

    public void TryRebuild()
    {
        if (this == null) return;
        var window = Window;
        if (window != null && window.IsShown) Populate();
    }
}
