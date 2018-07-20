<?xml version="1.0" ?>
<xsl:stylesheet version="1.0"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:wix="http://schemas.microsoft.com/wix/2006/wi">

  <!-- Copy all attributes and elements to the output. -->
  <xsl:template match="@*|*">
    <xsl:copy>
      <xsl:apply-templates select="@*" />
      <xsl:apply-templates select="*" />
    </xsl:copy>
  </xsl:template>

  <xsl:output method="xml" indent="yes" />

  <xsl:key name="pdb-search" match="wix:Component[contains(wix:File/@Source, '.pdb')]" use="@Id" />
  <xsl:template match="wix:Component[key('pdb-search', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('pdb-search', @Id)]" />

  <xsl:key name="xml-search" match="wix:Component[contains(wix:File/@Source, '.xml')]" use="@Id" />
  <xsl:template match="wix:Component[key('xml-search', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('xml-search', @Id)]" />

  <xsl:key name="vshost-search" match="wix:Component[contains(wix:File/@Source, '.vshost.')]" use="@Id" />
  <xsl:template match="wix:Component[key('vshost-search', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('vshost-search', @Id)]" />

  <xsl:key name="suo-search" match="wix:Component[contains(wix:File/@Source, '.suo')]" use="@Id" />
  <xsl:template match="wix:Component[key('suo-search', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('suo-search', @Id)]" />

  <xsl:key name="manifest-search" match="wix:Component[contains(wix:File/@Source, '.manifest')]" use="@Id" />
  <xsl:template match="wix:Component[key('manifest-search', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('manifest-search', @Id)]" />
  
</xsl:stylesheet>