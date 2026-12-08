from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
files=list((root/'src/Core').rglob('*.cs'))
assert files
for f in files:
    s=f.read_text(encoding='utf-8-sig')
    assert 'Application.DoEvents();' not in s, f
    assert '\x00' not in s, f
for name in ['ClearHeight/Commands','LowHeight/LowHeightCommand','CeilingSpace/AbCeilingCommand']:
    s=(root/'src/Core'/ (name+'.cs')).read_text()
    assert '.UseAvf' in s and 'AvfPreview.Pick' not in s and 'AvfPreview.Draw' in s and 'BatchViews.Pick' in s
for name in ['PBCord.csproj','PBCord.addin.example']: ET.parse(root/name)
print(f'PASS: {len(files)} C# files; encoding, no DoEvents call, AVF/batch wiring, XML. Not a compiler test.')
assert 'FluentWorkspace.Arrange(this' in (root/'src/Core/ClearHeight/SettingsForm.cs').read_text()
for name in ['LowHeight/LowHeightForm','CeilingSpace/AbCeilingForm']:
    source=(root/'src/Core'/(name+'.cs')).read_text()
    assert ': SettingsLayout' in source and 'FluentSettingsPresenter.Show(this' in source, name
    assert 'new ComboBox' not in source and 'new NumericUpDown' not in source, name
presenter=(root/'src/Core/Common/FluentSettingsPresenter.cs').read_text()
assert 'new W.Window' in presenter and 'SettingsLayout state' in presenter
loader=(root/'src/Loader/Loader.cs').read_text()
assert 'Add(edit,"PB_Edit"' in loader
assert 'new LowHeightEditCommand().Execute' not in (root/'src/Core/LowHeight/LowHeightCommand.cs').read_text()
assert len(list((root/'src/Loader/Icons').glob('PB_*.png')))==28
ET.parse(root/'src/Loader/PBCord.Loader.csproj')
print('PASS: workspace wiring, separate edit panel, 28 icon files, loader XML.')

ceiling_service = (root/'src/Core/CeilingSpace/AbCeilingService.cs').read_text(encoding='utf-8-sig')
ceiling_form = (root/'src/Core/CeilingSpace/AbCeilingForm.cs').read_text(encoding='utf-8-sig')
ceiling_rules = (root/'src/Core/CeilingSpace/CeilingFootprintRules.cs').read_text(encoding='utf-8-sig')
assert 'UseCeilingBoundingRectangle' in ceiling_service
assert 'CeilingBoundingRectangle(' in ceiling_service
assert 'CeilingFootprintRules.IsValidRectangle' in ceiling_service
assert 'CeilRect' in ceiling_form
assert 'S("CeilRect", "0") == "1"' in ceiling_form
assert 'UseCeilingBoundingRectangle = _cbCeilingRect.Checked' in ceiling_form
assert 'Checked = false' in ceiling_form
assert 'IsValidRectangle' in ceiling_rules
print('PASS: optional rectangular ceiling scope, legacy default, and settings persistence.')
