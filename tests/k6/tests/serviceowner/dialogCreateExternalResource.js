import { describe, expect, expectStatusFor, postSO, purgeSO } from '../../common/testimports.js';
import { default as dialogToInsert } from './testdata/01-create-dialog.js';

// A service owner may only refer to resources it owns, matched on organization number. This resource is
// owned by the default test service owner in every environment the suite runs against, and differs
// from the dialog's own service resource.
const availableExternalResource = "urn:altinn:resource:ttd-dialogporten-automated-tests-2";

export default function () {

    function testDialogCreate(type, authorizationAttribute, expectedStatus, expectErrors = false) {
        let dialog = dialogToInsert();
        dialog[type][0].authorizationAttribute = authorizationAttribute;
        let r = postSO('dialogs', dialog);
        expectStatusFor(r).to.equal(expectedStatus);
        expect(r, 'response').to.have.validJsonBody();

        if (expectedStatus === 201) {
            let r2 = purgeSO('dialogs/' + r.json());
            expectStatusFor(r2).to.equal(204);
        }

        if (expectErrors) {
            expect(r.json(), 'response').to.have.property('errors');
        }
    }

    describe('Attempt dialog create with API action referring available external resource', () => {
        testDialogCreate('apiActions', availableExternalResource, 201);
    });

    describe('Attempt dialog create with GUI action referring available external resource', () => {
        testDialogCreate('guiActions', availableExternalResource, 201);
    });

    describe('Attempt dialog create with dialog transmission referring available external resource', () => {
        testDialogCreate('transmissions', availableExternalResource, 201);
    });

    describe('Attempt dialog create with API action referring unavailable resource', () => {
        testDialogCreate('apiActions', "urn:altinn:resource:notavailable", 403, true);
    });

    describe('Attempt dialog create with GUI action referring unavailable resource', () => {
        testDialogCreate('guiActions', "urn:altinn:resource:notavailable", 403, true);
    });

    describe('Attempt dialog create with dialog transmission referring unavailable resource', () => {
        testDialogCreate('transmissions', "urn:altinn:resource:notavailable", 403, true);
    });
}
