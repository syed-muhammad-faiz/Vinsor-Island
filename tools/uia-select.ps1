Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::RootElement
$win = $null
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)) {
    if ($w.Current.Name -like "*Settings*") { $win = $w; break }
}
if ($null -eq $win) { "NO WINDOW"; exit 1 }
"WINDOW: " + $win.Current.Name
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $args[0])
$el = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
if ($null -eq $el) { "NO ELEMENT " + $args[0]; exit 1 }
"ELEMENT: " + $el.Current.ControlType.ProgrammaticName
try {
    $pat = $el.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $pat.Select()
    "SELECTED"
} catch { "SELECT FAILED: " + $_.Exception.Message }
