Feature: Create a chain
  A new chain is created in the browser: its keys and signed genesis block are generated,
  and the chain is offered as a .signchain file.

  Scenario: A new chain is created and downloaded as a SignChain file
    Given I open the page "new"
    When I click the button "Create chain"
    Then I see the section "Chain created"
    When I download "chain.signchain"
    Then the download is a SignChain archive named "chain.signchain"

  Scenario: A threshold that is not a strict majority is refused
    Given I open the page "new"
    When I set "Threshold N (data blocks)" to "1"
    Then I see the text "must be a strict majority of 3 members"
    And the button "Create chain" is disabled

  Scenario: Blocks show that this device issued their time stamp
    Given I open the page "new"
    When I click the button "Create chain"
    And I click the button "Open the chain"
    Then I see the text "This device"
