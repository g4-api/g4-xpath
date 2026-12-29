namespace G4.Xpath.Sap.UnitTests;

[TestClass]
[TestCategory("XPath")]
[TestCategory("UnitTest")]
public sealed class DriverCompatibilityTests
{
    [TestMethod(DisplayName = "Verify XPath 1.0 locators select the same elements of a session as the driver.")]
    #region *** Data Set ***
    [DataRow("/GuiSession")]
    [DataRow("/GuiSession/GuiMainWindow/GuiUserArea")]
    [DataRow("./GuiSession/GuiMainWindow")]
    [DataRow("GuiSession/*")]
    [DataRow("/*/*[2]")]
    [DataRow("/*//GuiButton")]
    [DataRow("//*")]
    [DataRow("//GuiComponent")]
    [DataRow("//GuiButton")]
    [DataRow("//guibutton")]
    [DataRow("//GuiButton[2]")]
    [DataRow("//GuiButton[02]")]
    [DataRow("//GuiButton[0]")]
    [DataRow("//GuiContainer[2]/GuiButton[1]")]
    [DataRow("//GuiContainer//GuiButton[@text='OK'][1]")]
    [DataRow("//GuiContainer[1][2]")]
    [DataRow("//*//*")]
    [DataRow("//*//GuiButton[1]")]
    [DataRow("(//GuiButton)[2]")]
    [DataRow("//GuiButton[last()]")]
    [DataRow("//GuiButton[last()-1]")]
    [DataRow("//GuiButton[position()=2]")]
    [DataRow("//GuiButton[@text='OK']")]
    [DataRow("//GuiButton[ @text = \"It's\" ]")]
    [DataRow("//GuiButton[@text='OK' and @tooltip='Save data']")]
    [DataRow("//GuiButton[@text='OK' or @text='x']")]
    [DataRow("//GuiButton[contains(@text,'O')]")]
    [DataRow("//GuiButton[starts-with(@name,'btn')][2]")]
    [DataRow("//GuiButton[not(@tooltip)]")]
    [DataRow("//GuiButton[@changeable='true']")]
    [DataRow("//GuiButton[@changeable=true()]")]
    [DataRow("//GuiButton[string-length(@text)=2]")]
    [DataRow("//GuiButton/..")]
    [DataRow("//GuiButton/parent::GuiContainer")]
    [DataRow("//GuiButton[../@name='cntB']")]
    [DataRow("//GuiTextField/preceding-sibling::GuiButton[1]")]
    [DataRow("//GuiContainer[1]/following-sibling::*")]
    [DataRow("//GuiTextField/ancestor::*[2]")]
    [DataRow("//GuiTextField[@text>5]")]
    [DataRow("//GuiTextField[@text=12]")]
    [DataRow("//GuiTextField[@text+1=13]")]
    [DataRow("//GuiTextField[number(@text)=12]")]
    [DataRow("//GuiContainer[contains(GuiButton/@text,'OK')]")]
    [DataRow("//GuiContainer[GuiTextField/@text='abc']")]
    [DataRow("//GuiContainer[count(GuiButton)=2]")]
    [DataRow("//GuiButton | //GuiTextField")]
    [DataRow("//*[self::GuiButton or self::GuiTextField]")]
    [DataRow("//*[local-name()='GuiButton']")]
    [DataRow("//*[name()='GuiShell'][@subType='GridView']")]
    [DataRow("//*[@*='GridView']")]
    [DataRow("//*[attribute::text='OK']")]
    [DataRow("//GuiPasswordField[@text]")]
    [DataRow("//GuiPasswordField[not(@text)]")]
    [DataRow("//GuiShell[@text='']")]
    [DataRow("//GuiSession[@text]")]
    [DataRow("//*[@unknown='x']")]
    [DataRow("//GuiButton[@id='/app/con[0]/ses[0]/wnd[0]/usr/cntA/btnOK']")]
    [DataRow("//GuiLabel[@id='/app/con[0]/ses[0]/wnd[0]/usr/cntA/btnOK']")]
    [DataRow("//*[@id='/APP/con[0]/ses[0]/wnd[0]/usr/cntA/btnOK']")]
    [DataRow("//*[@id='/app/con[0]']")]
    [DataRow("//*[@id='/app/con[0]/ses[0]']")]
    [DataRow("//*[@id='wnd[0]/usr']")]
    [DataRow("//*[contains(@id,'cntB')]")]
    #endregion
    public void FindSessionElementsTest(string xpath)
    {
        // Arrange: get the result of the engine that existing locators were written for.
        var session = FakeSapElement.NewSession();
        var expected = DriverReference.FindElements(session, xpath);

        // Act: search with and without the direct strategies, which must never change a result.
        var optimized = new XPathResolver().GetSession(session).FindElements(xpath);
        var full = new XPathResolver(new XPathResolverOptions { EnableOptimization = false })
            .GetSession(session)
            .FindElements(xpath);

        // Assert: both results have the same elements in the same order.
        Assert.AreSequenceEqual(expected, optimized.Select(element => element.Id));
        Assert.AreSequenceEqual(expected, full.Select(element => element.Id));
    }

    [TestMethod(DisplayName = "Verify absolute locators from an element keep the results of the driver.")]
    #region *** Data Set ***
    [DataRow("//GuiButton")]
    [DataRow("//GuiContainer")]
    [DataRow("/GuiContainer/GuiButton[2]")]
    [DataRow("/GuiButton")]
    [DataRow("/*//GuiButton")]
    [DataRow("/*/*")]
    [DataRow("//GuiButton/..")]
    [DataRow("(//GuiButton)[last()]")]
    [DataRow("//GuiButton[../@name='cntB']")]
    [DataRow("//GuiTextField/preceding-sibling::*[1]")]
    [DataRow("//*[@id='/app/con[0]/ses[0]/wnd[0]/usr/cntB']")]
    [DataRow("//*[@id='/app/con[0]/ses[0]/wnd[0]/usr/cntA']")]
    [DataRow("//GuiButton[@id='/app/con[0]/ses[0]/wnd[0]/usr/cntB/btnOK']")]
    #endregion
    public void FindDescendantsTest(string xpath)
    {
        // Arrange: start at the second container, so a search in the whole session gives another result.
        var container = FakeSapElement.NewSession().GetTree().Single(node => node.Id.EndsWith("/cntB"));
        var expected = DriverReference.FindElements(container, xpath);

        // Act: search with and without the direct strategies.
        var optimized = new XPathResolver().GetElement(container).FindElements(xpath);
        var full = new XPathResolver(new XPathResolverOptions { EnableOptimization = false })
            .GetElement(container)
            .FindElements(xpath);

        // Assert: the search stays inside the element, as it does in the driver.
        Assert.AreSequenceEqual(expected, optimized.Select(element => element.Id));
        Assert.AreSequenceEqual(expected, full.Select(element => element.Id));
    }
}
