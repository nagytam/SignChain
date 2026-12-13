Feature: Open a chain
  A .signchain file is validated block by block when it is opened.

  Scenario: A downloaded chain opens and validates
    Given I have created and downloaded a chain
    And I open the page ""
    When I open the downloaded file
    Then I see the heading "chain.signchain"
    And I see the section "Policy"
    And I see the text "Valid: every block and signature checks out."

  Scenario: A file that is not a chain is refused
    Given I open the page ""
    When I open the file "notes.signchain" with the text "this is not a chain"
    Then I see the text "Could not open the file"
