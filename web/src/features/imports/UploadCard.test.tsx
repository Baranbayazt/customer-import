import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, uploadFile } from '../../lib/api';
import { renderWithProviders } from '../../test/render';
import { UploadCard } from './UploadCard';

vi.mock('../../lib/api', async (importActual) => ({
  ...(await importActual<typeof import('../../lib/api')>()),
  uploadFile: vi.fn(),
}));

const uploadMock = vi.mocked(uploadFile);
const csv = () => new File(['Customer ID\nC-1'], 'kasim.csv', { type: 'text/csv' });

async function choose(file: File) {
  const user = userEvent.setup({ applyAccept: false });
  renderWithProviders(<UploadCard />);
  await user.upload(screen.getByLabelText('CSV dosyası seç'), file);
  return user;
}

describe('UploadCard', () => {
  beforeEach(() => {
    uploadMock.mockReset();
  });

  it('rejects a non-CSV file before sending it', async () => {
    await choose(new File(['x'], 'notlar.txt'));

    expect(await screen.findByRole('alert')).toHaveTextContent('.csv');
    expect(uploadMock).not.toHaveBeenCalled();
  });

  it('shows real upload progress with a cancel action', async () => {
    uploadMock.mockImplementation((_path, _file, { onProgress }) => {
      onProgress(42);
      return new Promise(() => {});
    });
    await choose(csv());

    expect(await screen.findByRole('progressbar')).toHaveAttribute('aria-valuenow', '42');
    expect(screen.getByRole('button', { name: 'İptal' })).toBeInTheDocument();
  });

  it('lists the missing columns for HEADER_INVALID', async () => {
    uploadMock.mockRejectedValue(new ApiError(400, { code: 'HEADER_INVALID', missingColumns: ['National ID', 'Birth Date'] }));
    await choose(csv());

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Zorunlu sütunlar eksik:');
    expect(alert).toHaveTextContent('National ID');
    expect(alert).toHaveTextContent('Birth Date');
    expect(screen.queryByRole('button', { name: 'Yeniden dene' })).not.toBeInTheDocument();
  });

  it('offers a retry after a network failure', async () => {
    uploadMock.mockRejectedValueOnce(new ApiError(0)).mockReturnValueOnce(new Promise(() => {}));
    const user = await choose(csv());

    expect(await screen.findByRole('alert')).toHaveTextContent('Yükleme tamamlanamadı.');
    await user.click(screen.getByRole('button', { name: 'Yeniden dene' }));

    expect(uploadMock).toHaveBeenCalledTimes(2);
  });

  it('confirms an accepted upload with a link to its detail', async () => {
    uploadMock.mockResolvedValue({ id: 'abc', referenceNo: 'IMP-20261129-000042', fileName: 'kasim.csv' });
    await choose(csv());

    expect(await screen.findByRole('link', { name: /IMP-20261129-000042/ })).toHaveAttribute('href', '/imports/abc');
  });

  it('keeps uploading when the user navigates away from the page', async () => {
    let signal: AbortSignal | undefined;
    uploadMock.mockImplementation((_path, _file, options) => {
      signal = options.signal;
      return new Promise(() => {});
    });
    const user = userEvent.setup({ applyAccept: false });
    const view = renderWithProviders(<UploadCard />);
    await user.upload(screen.getByLabelText('CSV dosyası seç'), csv());

    view.unmount();

    expect(signal?.aborted).toBe(false);
  });
});
